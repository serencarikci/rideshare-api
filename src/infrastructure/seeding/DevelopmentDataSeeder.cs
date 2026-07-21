using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RideShare.Application.Abstractions;
using RideShare.Application.Options;
using RideShare.Domain.Common;
using RideShare.Domain.Entities;
using RideShare.Domain.Services;
using RideShare.Infrastructure.Persistence;

namespace RideShare.Infrastructure.Seeding;

public static class DevelopmentDataSeeder
{
    public static readonly Guid DRIVER_ID = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid PASSENGER_1_ID = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid PASSENGER_2_ID = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public const string DRIVER_EMAIL = "driver@rideshare.dev";
    public const string PASSENGER_1_EMAIL = "passenger1@rideshare.dev";
    public const string PASSENGER_2_EMAIL = "passenger2@rideshare.dev";
    public const string DEV_PASSWORD = "Password123!";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var env = services.GetRequiredService<IHostEnvironment>();
        var dbOptions = services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        if (!env.IsDevelopment() || !dbOptions.SeedDevelopmentData)
        {
            return;
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RideShareDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();
        var routeCalculator = scope.ServiceProvider.GetRequiredService<GridRouteCalculator>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DevelopmentDataSeeder");

        await SeedCitiesAsync(db, cancellationToken);
        await SeedUsersAsync(db, hasher, clock, cancellationToken);
        await SeedTripsAsync(db, clock, routeCalculator, cancellationToken);
        logger.LogInformation("Development seed data applied.");
    }

    private static async Task SeedCitiesAsync(RideShareDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Cities.AnyAsync(cancellationToken))
        {
            return;
        }

        var cities = Enumerable.Range(IslandGrid.MIN_CITY_ID, IslandGrid.CITY_COUNT)
            .Select(id =>
            {
                var (x, y) = IslandGrid.ToCoordinates(id);
                return City.Create(id, IslandGrid.DefaultCityName(id), x, y);
            })
            .ToList();

        db.Cities.AddRange(cities);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedUsersAsync(
        RideShareDbContext db,
        IPasswordHasher hasher,
        IDateTimeProvider clock,
        CancellationToken cancellationToken)
    {
        await EnsureUserAsync(db, hasher, clock, DRIVER_ID, "Alex", "Driver", DRIVER_EMAIL, cancellationToken);
        await EnsureUserAsync(db, hasher, clock, PASSENGER_1_ID, "Pat", "Passenger", PASSENGER_1_EMAIL, cancellationToken);
        await EnsureUserAsync(db, hasher, clock, PASSENGER_2_ID, "Sam", "Rider", PASSENGER_2_EMAIL, cancellationToken);
    }

    private static async Task EnsureUserAsync(
        RideShareDbContext db,
        IPasswordHasher hasher,
        IDateTimeProvider clock,
        Guid id,
        string first,
        string last,
        string email,
        CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(u => u.Id == id || u.Email == email, cancellationToken))
        {
            return;
        }

        var user = User.CreateWithId(id, first, last, email, "pending", clock.UtcNow);
        user.SetPasswordHash(hasher.Hash(user, DEV_PASSWORD));
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedTripsAsync(
        RideShareDbContext db,
        IDateTimeProvider clock,
        GridRouteCalculator routeCalculator,
        CancellationToken cancellationToken)
    {
        if (await db.Trips.AnyAsync(cancellationToken))
        {
            return;
        }

        var departure = clock.UtcNow.AddDays(3);

        var draft = Trip.Create(
            DRIVER_ID, 1, 20, departure, "Draft coastal trip", 3, 8, 500, clock.UtcNow,
            routeCalculator.CalculateRoute(1, 20));

        var published = Trip.Create(
            DRIVER_ID, 1, 45, departure.AddHours(2), "Published northbound trip with intermediate cities", 4, 8, 500, clock.UtcNow,
            routeCalculator.CalculateRoute(1, 45));
        published.Publish(clock.UtcNow);

        var published2 = Trip.Create(
            DRIVER_ID, 15, 80, departure.AddDays(1), "East island published trip", 2, 8, 500, clock.UtcNow,
            routeCalculator.CalculateRoute(15, 80));
        published2.Publish(clock.UtcNow);

        db.Trips.AddRange(draft, published, published2);
        await db.SaveChangesAsync(cancellationToken);
    }
}
