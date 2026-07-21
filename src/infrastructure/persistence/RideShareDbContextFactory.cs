using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RideShare.Infrastructure.Persistence;

namespace RideShare.Infrastructure.Persistence;

public sealed class RideShareDbContextFactory : IDesignTimeDbContextFactory<RideShareDbContext>
{
    public RideShareDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<RideShareDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("Database__ConnectionString")
            ?? "Host=localhost;Port=5432;Database=rideshare;Username=rideshare;Password=rideshare";
        optionsBuilder.UseNpgsql(connectionString);
        return new RideShareDbContext(optionsBuilder.Options);
    }
}
