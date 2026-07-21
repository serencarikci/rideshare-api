using Microsoft.EntityFrameworkCore;
using RideShare.Application.Abstractions;
using RideShare.Domain.Entities;

namespace RideShare.Infrastructure.Persistence;

public sealed class RideShareDbContext : DbContext, IAppDbContext
{
    public RideShareDbContext(DbContextOptions<RideShareDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripParticipation> TripParticipations => Set<TripParticipation>();
    public DbSet<TripRouteCity> TripRouteCities => Set<TripRouteCity>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RideShareDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
