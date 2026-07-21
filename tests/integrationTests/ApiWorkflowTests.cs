using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RideShare.Application.Auth;
using RideShare.Application.Participations;
using RideShare.Application.Trips;
using RideShare.Domain.Enums;
using RideShare.Infrastructure.Persistence;
using RideShare.Infrastructure.Seeding;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace RideShare.IntegrationTests;

public sealed class RideShareApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("rideshare")
        .WithUsername("rideshare")
        .WithPassword("rideshare")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    private string _postgresCs = string.Empty;
    private string _redisCs = string.Empty;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _redis.StartAsync();
        _postgresCs = _postgres.GetConnectionString();
        _redisCs = _redis.GetConnectionString();
    }

    public new async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:ConnectionString", _postgresCs);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("Database:SeedDevelopmentData", "true");
        builder.UseSetting("Redis:ConnectionString", _redisCs);
        builder.UseSetting("Redis:Enabled", "true");
        builder.UseSetting("Jwt:Issuer", "rideshare-api-tests");
        builder.UseSetting("Jwt:Audience", "rideshare-clients-tests");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-32chars-min");
        builder.UseSetting("Jwt:ExpirationMinutes", "60");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<RideShareDbContext>));
            services.RemoveAll(typeof(RideShareDbContext));
            services.AddDbContext<RideShareDbContext>(options => options.UseNpgsql(_postgresCs));
        });
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<RideShareApiFactory>;

[Collection("api")]
public sealed class ApiWorkflowTests
{
    private static readonly JsonSerializerOptions JSON_OPTIONS = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly RideShareApiFactory _factory;

    public ApiWorkflowTests(RideShareApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_login_create_publish_search_and_participate_workflow()
    {
        var client = _factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterUserRequest(
            "Casey", "Driver", $"casey-{Guid.NewGuid():N}@example.com", "Password123!"));
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>(JSON_OPTIONS);
        auth.Should().NotBeNull();

        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var createTrip = await authed.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            1, 40, DateTime.UtcNow.AddDays(5), "Integration trip", 2));
        createTrip.StatusCode.Should().Be(HttpStatusCode.Created);
        var trip = await createTrip.Content.ReadFromJsonAsync<TripResponse>(JSON_OPTIONS);
        trip.Should().NotBeNull();
        trip!.Status.Should().Be(TripStatus.Draft);

        var publish = await authed.PatchAsJsonAsync($"/api/v1/trips/{trip.Id}/publication", new ChangeTripPublicationRequest(true));
        publish.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var search = await client.GetAsync("/api/v1/trips?originCityId=1&destinationCityId=40&page=1&pageSize=20");
        search.StatusCode.Should().Be(HttpStatusCode.OK);
        var searchPayload = await search.Content.ReadAsStringAsync();
        searchPayload.Should().Contain(trip.Id.ToString());

        var routeSearch = await client.GetAsync("/api/v1/trips/route-search?originCityId=1&destinationCityId=20&page=1&pageSize=20");
        routeSearch.StatusCode.Should().Be(HttpStatusCode.OK);

        var passengerRegister = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterUserRequest(
            "Riley", "Passenger", $"riley-{Guid.NewGuid():N}@example.com", "Password123!"));
        var passengerAuth = await passengerRegister.Content.ReadFromJsonAsync<AuthResponse>(JSON_OPTIONS);
        using var passengerClient = _factory.CreateClient();
        passengerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", passengerAuth!.AccessToken);

        var requestParticipation = await passengerClient.PostAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/participations",
            new CreateParticipationRequest(1));
        requestParticipation.StatusCode.Should().Be(HttpStatusCode.Created);
        var participation = await requestParticipation.Content.ReadFromJsonAsync<ParticipationResponse>(JSON_OPTIONS);

        var accept = await authed.PatchAsync($"/api/v1/trips/{trip.Id}/participations/{participation!.Id}/accept", null);
        accept.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var tripAfter = await authed.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}", JSON_OPTIONS);
        tripAfter!.AvailableSeatCount.Should().Be(1);

        var cancel = await passengerClient.DeleteAsync($"/api/v1/trips/{trip.Id}/participations/{participation.Id}");
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var tripRestored = await authed.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}", JSON_OPTIONS);
        tripRestored!.AvailableSeatCount.Should().Be(2);
    }

    [Fact]
    public async Task Reject_and_duplicate_participation_and_forbidden_flows()
    {
        var client = _factory.CreateClient();

        var driver = await RegisterAsync(client, "Drv");
        var passenger = await RegisterAsync(client, "Pax");
        var stranger = await RegisterAsync(client, "Str");

        using var driverClient = Authed(driver.AccessToken);
        using var passengerClient = Authed(passenger.AccessToken);
        using var strangerClient = Authed(stranger.AccessToken);

        var trip = await CreatePublishedTripAsync(driverClient, seatCapacity: 2);

        var participationResponse = await passengerClient.PostAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/participations",
            new CreateParticipationRequest(1));
        var participation = await participationResponse.Content.ReadFromJsonAsync<ParticipationResponse>(JSON_OPTIONS);

        var duplicate = await passengerClient.PostAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/participations",
            new CreateParticipationRequest(1));
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var forbiddenAccept = await strangerClient.PatchAsync(
            $"/api/v1/trips/{trip.Id}/participations/{participation!.Id}/accept", null);
        forbiddenAccept.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var reject = await driverClient.PatchAsync(
            $"/api/v1/trips/{trip.Id}/participations/{participation.Id}/reject", null);
        reject.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var selfJoin = await driverClient.PostAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/participations",
            new CreateParticipationRequest(1));
        selfJoin.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var missing = await driverClient.GetAsync($"/api/v1/trips/{Guid.NewGuid()}");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await missing.Content.ReadAsStringAsync();
        problem.Should().Contain("traceId");
    }

    [Fact]
    public async Task Concurrent_accept_never_exceeds_capacity()
    {
        var client = _factory.CreateClient();
        var driver = await RegisterAsync(client, "CapDriver");
        using var driverClient = Authed(driver.AccessToken);
        var trip = await CreatePublishedTripAsync(driverClient, seatCapacity: 1);

        var passengers = new List<AuthResponse>();
        for (var i = 0; i < 8; i++)
        {
            passengers.Add(await RegisterAsync(client, $"P{i}"));
        }

        var participationIds = new List<Guid>();
        foreach (var p in passengers)
        {
            using var pClient = Authed(p.AccessToken);
            var response = await pClient.PostAsJsonAsync(
                $"/api/v1/trips/{trip.Id}/participations",
                new CreateParticipationRequest(1));
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var body = await response.Content.ReadFromJsonAsync<ParticipationResponse>(JSON_OPTIONS);
            participationIds.Add(body!.Id);
        }

        var acceptTasks = participationIds.Select(async id =>
        {
            using var local = Authed(driver.AccessToken);
            return await local.PatchAsync($"/api/v1/trips/{trip.Id}/participations/{id}/accept", null);
        });

        var results = await Task.WhenAll(acceptTasks);
        results.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        results.Count(r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity)
            .Should().BeGreaterThan(0);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RideShareDbContext>();
        var persisted = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        persisted.AvailableSeatCount.Should().Be(0);
        persisted.AvailableSeatCount.Should().BeLessThanOrEqualTo(persisted.SeatCapacity);

        var acceptedCount = await db.TripParticipations.CountAsync(p =>
            p.TripId == trip.Id && p.Status == ParticipationStatus.Accepted);
        acceptedCount.Should().Be(1);
    }

    [Fact]
    public async Task Dev_seed_users_can_login()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(
            DevelopmentDataSeeder.DRIVER_EMAIL,
            DevelopmentDataSeeder.DEV_PASSWORD));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Validation_errors_return_problem_details()
    {
        var client = _factory.CreateClient();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterUserRequest(
            "", "", "not-an-email", "short"));
        register.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var body = await register.Content.ReadAsStringAsync();
        body.Should().Contain("errors");
        body.Should().Contain("traceId");
    }

    private HttpClient Authed(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<AuthResponse> RegisterAsync(HttpClient client, string prefix)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterUserRequest(
            prefix, "User", $"{prefix}-{Guid.NewGuid():N}@example.com", "Password123!"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(JSON_OPTIONS))!;
    }

    private static async Task<TripResponse> CreatePublishedTripAsync(HttpClient driverClient, int seatCapacity)
    {
        var create = await driverClient.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            5, 55, DateTime.UtcNow.AddDays(4), "Capacity trip", seatCapacity));
        create.EnsureSuccessStatusCode();
        var trip = (await create.Content.ReadFromJsonAsync<TripResponse>(JSON_OPTIONS))!;
        var publish = await driverClient.PatchAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/publication",
            new ChangeTripPublicationRequest(true));
        publish.EnsureSuccessStatusCode();
        return trip;
    }
}
