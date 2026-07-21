using RideShare.Application.Auth;
using RideShare.Application.Cities;
using RideShare.Application.Participations;
using RideShare.Application.Trips;
using RideShare.Domain.Enums;

namespace RideShare.Api.Endpoints;

public static class ApiEndpoints
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");

        MapAuth(api);
        MapUsers(api);
        MapCities(api);
        MapTrips(api);
        MapParticipations(api);

        return app;
    }

    private static void MapAuth(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterUserRequest request, AuthService auth, CancellationToken ct) =>
            {
                var result = await auth.RegisterAsync(request, ct);
                return Results.Created($"/api/v1/users/{result.User.Id}", result);
            })
            .AllowAnonymous()
            .RequireRateLimiting("auth")
            .WithSummary("Register a new user");

        group.MapPost("/login", async (LoginRequest request, AuthService auth, CancellationToken ct) =>
            {
                var result = await auth.LoginAsync(request, ct);
                return Results.Ok(result);
            })
            .AllowAnonymous()
            .RequireRateLimiting("auth")
            .WithSummary("Login and receive a JWT");
    }

    private static void MapUsers(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/users").WithTags("Users");

        group.MapGet("/{userId:guid}", async (Guid userId, AuthService auth, CancellationToken ct) =>
            {
                var user = await auth.GetUserAsync(userId, ct);
                return Results.Ok(user);
            })
            .RequireAuthorization()
            .WithSummary("Get user by id");
    }

    private static void MapCities(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/cities").WithTags("Cities");

        group.MapGet("/", async (CityService cities, CancellationToken ct) =>
            {
                var result = await cities.GetAllAsync(ct);
                return Results.Ok(result);
            })
            .AllowAnonymous()
            .WithSummary("List all island cities");

        group.MapGet("/{cityId:int}", async (int cityId, CityService cities, CancellationToken ct) =>
            {
                var city = await cities.GetByIdAsync(cityId, ct);
                return Results.Ok(city);
            })
            .AllowAnonymous()
            .WithSummary("Get city by id");
    }

    private static void MapTrips(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/trips").WithTags("Trips");

        group.MapPost("/", async (CreateTripRequest request, TripService trips, CancellationToken ct) =>
            {
                var trip = await trips.CreateAsync(request, ct);
                return Results.Created($"/api/v1/trips/{trip.Id}", trip);
            })
            .RequireAuthorization()
            .WithSummary("Create a trip plan");

        group.MapGet("/route-search", async (
                int originCityId,
                int destinationCityId,
                DateOnly? departureDate,
                int? minimumAvailableSeats,
                string? sortBy,
                bool? sortDescending,
                int? page,
                int? pageSize,
                TripService trips,
                CancellationToken ct) =>
            {
                var query = new RouteSearchQuery
                {
                    OriginCityId = originCityId,
                    DestinationCityId = destinationCityId,
                    DepartureDate = departureDate,
                    MinimumAvailableSeats = minimumAvailableSeats,
                    SortBy = sortBy ?? "departureAtUtc",
                    SortDescending = sortDescending ?? false,
                    Page = page,
                    PageSize = pageSize
                };
                var result = await trips.RouteSearchAsync(query, ct);
                return Results.Ok(result);
            })
            .AllowAnonymous()
            .RequireRateLimiting("search")
            .WithSummary("Search published trips whose routes pass through origin then destination");

        group.MapGet("/{tripId:guid}", async (Guid tripId, TripService trips, CancellationToken ct) =>
            {
                var trip = await trips.GetByIdAsync(tripId, ct);
                return Results.Ok(trip);
            })
            .AllowAnonymous()
            .WithSummary("Get trip by id");

        group.MapGet("/", async (
                int? originCityId,
                int? destinationCityId,
                DateOnly? departureDate,
                TripStatus? status,
                int? minimumAvailableSeats,
                string? sortBy,
                bool? sortDescending,
                int? page,
                int? pageSize,
                TripService trips,
                CancellationToken ct) =>
            {
                var query = new TripSearchQuery
                {
                    OriginCityId = originCityId,
                    DestinationCityId = destinationCityId,
                    DepartureDate = departureDate,
                    Status = status,
                    MinimumAvailableSeats = minimumAvailableSeats,
                    SortBy = sortBy ?? "departureAtUtc",
                    SortDescending = sortDescending ?? false,
                    Page = page,
                    PageSize = pageSize
                };
                var result = await trips.SearchAsync(query, ct);
                return Results.Ok(result);
            })
            .AllowAnonymous()
            .RequireRateLimiting("search")
            .WithSummary("Search trips by origin/destination and filters");

        group.MapPatch("/{tripId:guid}/publication", async (
                Guid tripId,
                ChangeTripPublicationRequest request,
                TripService trips,
                CancellationToken ct) =>
            {
                await trips.ChangePublicationAsync(tripId, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithSummary("Publish or unpublish a trip");

        group.MapPatch("/{tripId:guid}", async (
                Guid tripId,
                UpdateTripRequest request,
                TripService trips,
                CancellationToken ct) =>
            {
                var trip = await trips.UpdateAsync(tripId, request, ct);
                return Results.Ok(trip);
            })
            .RequireAuthorization()
            .WithSummary("Update a trip");

        group.MapDelete("/{tripId:guid}", async (Guid tripId, TripService trips, CancellationToken ct) =>
            {
                await trips.DeleteAsync(tripId, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithSummary("Cancel a trip");
    }

    private static void MapParticipations(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/trips/{tripId:guid}/participations").WithTags("Participations");

        group.MapPost("/", async (
                Guid tripId,
                CreateParticipationRequest request,
                ParticipationService participations,
                CancellationToken ct) =>
            {
                var result = await participations.RequestAsync(tripId, request, ct);
                return Results.Created($"/api/v1/trips/{tripId}/participations/{result.Id}", result);
            })
            .RequireAuthorization()
            .RequireRateLimiting("participation")
            .WithSummary("Request participation in a published trip");

        group.MapGet("/", async (Guid tripId, ParticipationService participations, CancellationToken ct) =>
            {
                var result = await participations.ListByTripAsync(tripId, ct);
                return Results.Ok(result);
            })
            .RequireAuthorization()
            .WithSummary("List participations for a trip (driver only)");

        group.MapPatch("/{participationId:guid}/accept", async (
                Guid tripId,
                Guid participationId,
                ParticipationService participations,
                CancellationToken ct) =>
            {
                await participations.AcceptAsync(tripId, participationId, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithSummary("Accept a participation request");

        group.MapPatch("/{participationId:guid}/reject", async (
                Guid tripId,
                Guid participationId,
                ParticipationService participations,
                CancellationToken ct) =>
            {
                await participations.RejectAsync(tripId, participationId, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithSummary("Reject a participation request");

        group.MapDelete("/{participationId:guid}", async (
                Guid tripId,
                Guid participationId,
                ParticipationService participations,
                CancellationToken ct) =>
            {
                await participations.CancelAsync(tripId, participationId, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithSummary("Cancel own participation request");
    }
}
