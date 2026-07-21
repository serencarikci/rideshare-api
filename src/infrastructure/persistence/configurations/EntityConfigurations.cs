using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RideShare.Domain.Entities;

namespace RideShare.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.HasIndex(x => x.Email).IsUnique();
    }
}

public sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("cities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.GridX).IsRequired();
        builder.Property(x => x.GridY).IsRequired();
        builder.HasIndex(x => new { x.GridX, x.GridY }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("CK_cities_grid", "\"GridX\" >= 0 AND \"GridX\" <= 19 AND \"GridY\" >= 0 AND \"GridY\" <= 9"));
    }
}

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("trips");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.Property(x => x.SeatCapacity).IsRequired();
        builder.Property(x => x.AvailableSeatCount).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.DepartureAtUtc).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.Property(x => x.ConcurrencyToken)
            .IsConcurrencyToken()
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate();

        builder.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.OriginCity).WithMany().HasForeignKey(x => x.OriginCityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DestinationCity).WithMany().HasForeignKey(x => x.DestinationCityId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.RouteCities)
            .WithOne(x => x.Trip)
            .HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Participations)
            .WithOne(x => x.Trip)
            .HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.RouteCities).HasField("_routeCities").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Participations).HasField("_participations").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.OriginCityId, x.DestinationCityId });
        builder.HasIndex(x => x.DepartureAtUtc);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_trips_seats", "\"SeatCapacity\" > 0 AND \"AvailableSeatCount\" >= 0 AND \"AvailableSeatCount\" <= \"SeatCapacity\"");
            t.HasCheckConstraint("CK_trips_cities", "\"OriginCityId\" <> \"DestinationCityId\"");
        });
    }
}

public sealed class TripParticipationConfiguration : IEntityTypeConfiguration<TripParticipation>
{
    public void Configure(EntityTypeBuilder<TripParticipation> builder)
    {
        builder.ToTable("trip_participations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.RequestedSeatCount).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasOne(x => x.Passenger).WithMany().HasForeignKey(x => x.PassengerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.TripId);
        builder.HasIndex(x => x.PassengerId);
        builder.HasIndex(x => new { x.TripId, x.PassengerId, x.Status });

        builder.HasIndex(x => new { x.TripId, x.PassengerId })
            .IsUnique()
            .HasFilter("\"Status\" IN ('Pending', 'Accepted')");

        builder.ToTable(t => t.HasCheckConstraint("CK_participations_seats", "\"RequestedSeatCount\" > 0"));
    }
}

public sealed class TripRouteCityConfiguration : IEntityTypeConfiguration<TripRouteCity>
{
    public void Configure(EntityTypeBuilder<TripRouteCity> builder)
    {
        builder.ToTable("trip_route_cities");
        builder.HasKey(x => new { x.TripId, x.CityId, x.Sequence });
        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CityId, x.Sequence });
        builder.HasIndex(x => new { x.TripId, x.Sequence }).IsUnique();
    }
}
