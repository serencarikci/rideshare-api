using Microsoft.EntityFrameworkCore;
using RideShare.Domain.Entities;

namespace RideShare.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<City> Cities { get; }
    DbSet<Trip> Trips { get; }
    DbSet<TripParticipation> TripParticipations { get; }
    DbSet<TripRouteCity> TripRouteCities { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    void ClearChangeTracker();
}
