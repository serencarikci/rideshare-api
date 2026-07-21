# RideShare API

Production-oriented ride-sharing REST API built with .NET 10, PostgreSQL, Redis, and Docker.

This project was originally inspired by a time-boxed backend technical assessment and was later redesigned as a production-oriented portfolio project.

## Overview

Drivers publish personal car trips between cities on a rectangular island grid. Passengers search exact origin/destination pairs or route-through matches, then request seats. Seat acceptance is concurrency-safe across horizontally scaled API instances.

## Background

The original assessment prototype used in-memory static collections, action-based routing, and brittle grid heuristics. This repository rebuilds the same business intent with Clean Architecture, persistent storage, JWT auth, caching, observability, automated tests, and Docker Compose.

## Business Requirements

1. Create a trip with origin, destination, departure time, description, and seat capacity.
2. Publish / unpublish a trip.
3. Search published trips by origin and destination.
4. Request participation until capacity is full (pending → accept/reject/cancel workflow).
5. Optional route search: find published trips whose ordered route passes through requested origin **before** destination.

Island model:

- Width 1000 km × height 500 km
- Cities are 50 km squares → **20 × 10 = 200 cities**
- Mapping: `cityId = gridY * 20 + gridX + 1`

## Architecture

```mermaid
flowchart LR
  Client --> Nginx
  Nginx --> Api1[API instance]
  Nginx --> Api2[API instance]
  Nginx --> Api3[API instance]
  Api1 --> PostgreSQL
  Api2 --> PostgreSQL
  Api3 --> PostgreSQL
  Api1 --> Redis
  Api2 --> Redis
  Api3 --> Redis
```

Layers:

- `RideShare.Domain` — entities, enums, route calculator, domain rules
- `RideShare.Application` — use cases, DTOs, FluentValidation, abstractions
- `RideShare.Infrastructure` — EF Core/PostgreSQL, Redis, JWT, seeding
- `RideShare.Api` — HTTP endpoints, middleware, Swagger, health, rate limiting

## Technology Stack

- .NET 10 / ASP.NET Core Minimal APIs
- Entity Framework Core + PostgreSQL
- Redis distributed cache
- FluentValidation, Serilog, JWT Bearer
- xUnit, FluentAssertions, Testcontainers
- Docker / Docker Compose / Nginx
- GitHub Actions

## Domain Model

- **User** — identity + credentials hash
- **City** — grid coordinates
- **Trip** — draft/published lifecycle, capacity, optimistic concurrency token (`xmin`)
- **TripParticipation** — pending/accepted/rejected/cancelled
- **TripRouteCity** — ordered route cities persisted for efficient route search

## REST Endpoint Summary

| Method | Path | Auth |
|--------|------|------|
| POST | `/api/v1/auth/register` | Anonymous |
| POST | `/api/v1/auth/login` | Anonymous |
| GET | `/api/v1/users/{userId}` | JWT |
| GET | `/api/v1/cities` | Anonymous |
| GET | `/api/v1/cities/{cityId}` | Anonymous |
| POST | `/api/v1/trips` | JWT |
| GET | `/api/v1/trips/{tripId}` | Anonymous |
| GET | `/api/v1/trips` | Anonymous |
| GET | `/api/v1/trips/route-search` | Anonymous |
| PATCH | `/api/v1/trips/{tripId}/publication` | JWT (driver) |
| PATCH | `/api/v1/trips/{tripId}` | JWT (driver) |
| DELETE | `/api/v1/trips/{tripId}` | JWT (driver) |
| POST | `/api/v1/trips/{tripId}/participations` | JWT |
| GET | `/api/v1/trips/{tripId}/participations` | JWT (driver) |
| PATCH | `/api/v1/trips/{tripId}/participations/{id}/accept` | JWT (driver) |
| PATCH | `/api/v1/trips/{tripId}/participations/{id}/reject` | JWT (driver) |
| DELETE | `/api/v1/trips/{tripId}/participations/{id}` | JWT (passenger) |

## Grid and Route Model

Deterministic Manhattan path: move horizontally first, then vertically.

```text
City IDs (excerpt)
 1  2  3 ... 20
21 22 23 ... 40
...
181 ...     200

Example route 1 → 23:
1 → 2 → 3 → 23
```

```mermaid
flowchart LR
  C1[1] --> C2[2] --> C3[3] --> C23[23]
```

Route-search match requires origin index < destination index in the persisted route.

## Horizontal Scalability

- Stateless API (no static business collections)
- PostgreSQL is the source of truth
- Redis is an optional cache (API continues if Redis is down)
- Compose + Nginx demonstrates multi-instance routing:

```bash
docker compose up --build --scale api=3
```

Traffic is exposed on `http://localhost:18080` through Nginx.

## Concurrency-safe Seat Allocation

```mermaid
sequenceDiagram
  participant P as Passenger API calls
  participant D as Driver Accept
  participant API as API Instance
  participant DB as PostgreSQL
  P->>API: POST participation (Pending)
  API->>DB: Insert participation
  D->>API: PATCH accept
  API->>DB: Load trip + xmin token
  API->>API: Domain accept / decrease seats
  API->>DB: Update with optimistic concurrency
  alt xmin conflict
    DB-->>API: concurrency failure
    API->>DB: Reload and retry / conflict
  end
```

Accepted seats never exceed `SeatCapacity`. A partial unique index prevents duplicate active participations.

## Authentication and Authorization

- Register / login issue JWT access tokens
- Passwords hashed with ASP.NET Identity `PasswordHasher`
- Drivers manage their trips and accept/reject requests
- Passengers create/cancel their own participations
- Drivers cannot join their own trips

## Redis Caching

Cached:

- City list / city by id
- Trip search / route-search pages

Invalidated on trip create/update/publish/unpublish/cancel and participation accept/cancel.

## Database Design

PostgreSQL tables: `users`, `cities`, `trips`, `trip_participations`, `trip_route_cities`.

Indexes cover status, origin/destination, departure, route city lookup, and active participation uniqueness.

### Migrations

- Development / Compose: migrations apply on startup when `Database:ApplyMigrationsOnStartup=true`
- Production: run explicitly, for example:

```bash
dotnet ef database update \
  --project src/infrastructure \
  --startup-project src/api
```

Do not enable automatic migration apply in production unless you intentionally accept that operational trade-off.

## Docker Setup

```bash
docker compose up --build
```

Services: PostgreSQL, Redis, API, Nginx.

- API via proxy: http://localhost:18080
- Swagger (Development): http://localhost:18080/swagger
- Live: http://localhost:18080/health/live
- Ready: http://localhost:18080/health/ready

## Local Setup

Prerequisites: .NET 10 SDK, Docker.

```bash
dotnet restore
dotnet build
dotnet run --project src/api
```

Default local URL: http://localhost:5080/swagger

## Configuration

See `appsettings.json`, `appsettings.Development.json`, and `.env.example`.

Important sections: `Database`, `Redis`, `Jwt`, `TripConstraints`, `Pagination`, `Cache`, `RateLimiting`.

## Running Tests

```bash
dotnet test
```

Includes unit, architecture, and Testcontainers-based integration tests (Docker required).

## Swagger Usage

1. Open `/swagger`
2. Register or login
3. Authorize with `Bearer {token}`
4. Call protected endpoints

## Health Checks

- `/health/live` — process up
- `/health/ready` — PostgreSQL required; Redis degraded if unavailable

## GitHub Actions

Workflow `.github/workflows/ci.yml` restores, builds Release, runs all tests, and builds the Docker image on pushes/PRs to `main`.

## Example API Workflow (curl)

```bash
BASE=http://localhost:18080

# Register
curl -s -X POST "$BASE/api/v1/auth/register" \
  -H 'Content-Type: application/json' \
  -d '{"firstName":"Alex","lastName":"Driver","email":"alex@example.com","password":"Password123!"}'

# Login
TOKEN=$(curl -s -X POST "$BASE/api/v1/auth/login" \
  -H 'Content-Type: application/json' \
  -d '{"email":"driver@rideshare.dev","password":"Password123!"}' | jq -r .accessToken)

# Create trip
TRIP=$(curl -s -X POST "$BASE/api/v1/trips" \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"originCityId":1,"destinationCityId":45,"departureAtUtc":"2026-08-15T10:00:00Z","description":"Northbound","seatCapacity":3}')
TRIP_ID=$(echo "$TRIP" | jq -r .id)

# Publish
curl -s -X PATCH "$BASE/api/v1/trips/$TRIP_ID/publication" \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"publish":true}'

# Search
curl -s "$BASE/api/v1/trips?originCityId=1&destinationCityId=45&page=1&pageSize=20"

# Route search
curl -s "$BASE/api/v1/trips/route-search?originCityId=1&destinationCityId=20&page=1&pageSize=20"

# Passenger login + participation
PTOKEN=$(curl -s -X POST "$BASE/api/v1/auth/login" \
  -H 'Content-Type: application/json' \
  -d '{"email":"passenger1@rideshare.dev","password":"Password123!"}' | jq -r .accessToken)

PART=$(curl -s -X POST "$BASE/api/v1/trips/$TRIP_ID/participations" \
  -H "Authorization: Bearer $PTOKEN" -H 'Content-Type: application/json' \
  -d '{"requestedSeatCount":1}')
PART_ID=$(echo "$PART" | jq -r .id)

# Accept
curl -s -X PATCH "$BASE/api/v1/trips/$TRIP_ID/participations/$PART_ID/accept" \
  -H "Authorization: Bearer $TOKEN"

# Cancel participation
curl -s -X DELETE "$BASE/api/v1/trips/$TRIP_ID/participations/$PART_ID" \
  -H "Authorization: Bearer $PTOKEN"
```

## Development Credentials

**Development only** (seeded when `SeedDevelopmentData=true`):

| Email | Password | Role |
|-------|----------|------|
| driver@rideshare.dev | Password123! | Driver |
| passenger1@rideshare.dev | Password123! | Passenger |
| passenger2@rideshare.dev | Password123! | Passenger |

## Trade-offs and Design Decisions

- Minimal APIs over controllers for a focused surface area
- EF Core `DbSet` exposed via `IAppDbContext` instead of generic repositories
- PostgreSQL `xmin` optimistic concurrency rather than process locks
- Redis best-effort cache; never source of truth
- Automatic migrations only for Development/Compose convenience

## Future Improvements

- Refresh tokens / Identity full stack
- Outbox + domain events
- OpenTelemetry traces/metrics
- Read replicas and search projections
- Stronger route algorithms (A*) if road constraints expand

## License

MIT
