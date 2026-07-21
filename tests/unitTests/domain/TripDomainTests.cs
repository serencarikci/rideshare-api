using FluentAssertions;
using RideShare.Domain.Entities;
using RideShare.Domain.Enums;
using RideShare.Domain.Exceptions;
using RideShare.Domain.Services;

namespace RideShare.UnitTests.Domain;

public sealed class TripDomainTests
{
    private readonly GridRouteCalculator _routes = new();
    private readonly DateTime _now = new(2026, 7, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_trip_starts_as_draft_with_full_availability()
    {
        var trip = CreateTrip(seatCapacity: 3);
        trip.Status.Should().Be(TripStatus.Draft);
        trip.AvailableSeatCount.Should().Be(3);
        trip.RouteCities.Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void Publish_requires_future_departure_and_valid_route()
    {
        var trip = CreateTrip();
        trip.Publish(_now);
        trip.Status.Should().Be(TripStatus.Published);
    }

    [Fact]
    public void Cancelled_trip_cannot_be_republished()
    {
        var trip = CreateTrip();
        trip.Publish(_now);
        trip.Cancel(_now);
        var act = () => trip.Publish(_now);
        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Driver_cannot_participate_in_own_trip()
    {
        var driverId = Guid.NewGuid();
        var trip = CreateTrip(driverId: driverId);
        trip.Publish(_now);
        var act = () => trip.RequestParticipation(driverId, 1, _now);
        act.Should().Throw<ForbiddenException>();
    }

    [Fact]
    public void Duplicate_active_participation_is_rejected()
    {
        var trip = CreateTrip();
        trip.Publish(_now);
        var passenger = Guid.NewGuid();
        trip.RequestParticipation(passenger, 1, _now);
        var act = () => trip.RequestParticipation(passenger, 1, _now);
        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Accept_decreases_available_seats_and_cannot_exceed_capacity()
    {
        var trip = CreateTrip(seatCapacity: 1);
        trip.Publish(_now);
        var p1 = trip.RequestParticipation(Guid.NewGuid(), 1, _now);
        var p2 = trip.RequestParticipation(Guid.NewGuid(), 1, _now);
        trip.AcceptParticipation(p1.Id, trip.DriverId, _now);
        trip.AvailableSeatCount.Should().Be(0);

        var act = () => trip.AcceptParticipation(p2.Id, trip.DriverId, _now);
        act.Should().Throw<ConflictException>();
    }

    [Fact]
    public void Cancelling_accepted_participation_restores_seats()
    {
        var trip = CreateTrip(seatCapacity: 2);
        trip.Publish(_now);
        var passenger = Guid.NewGuid();
        var participation = trip.RequestParticipation(passenger, 1, _now);
        trip.AcceptParticipation(participation.Id, trip.DriverId, _now);
        trip.CancelParticipation(participation.Id, passenger, _now);
        trip.AvailableSeatCount.Should().Be(2);
        trip.AvailableSeatCount.Should().BeLessThanOrEqualTo(trip.SeatCapacity);
    }

    [Fact]
    public void Origin_and_destination_must_differ()
    {
        var act = () => Trip.Create(
            Guid.NewGuid(), 1, 1, _now.AddDays(1), "x", 2, 8, 500, _now, [1]);
        act.Should().Throw<ValidationException>();
    }

    [Fact]
    public void Seat_capacity_must_be_positive_and_within_max()
    {
        var act = () => CreateTrip(seatCapacity: 0);
        act.Should().Throw<ValidationException>();
        var act2 = () => CreateTrip(seatCapacity: 9);
        act2.Should().Throw<ValidationException>();
    }

    private Trip CreateTrip(Guid? driverId = null, int seatCapacity = 3) =>
        Trip.Create(
            driverId ?? Guid.NewGuid(),
            1,
            20,
            _now.AddDays(2),
            "Test trip",
            seatCapacity,
            8,
            500,
            _now,
            _routes.CalculateRoute(1, 20));
}
