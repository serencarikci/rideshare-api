using RideShare.Application.Auth;
using RideShare.Application.Cities;
using RideShare.Application.Participations;
using RideShare.Application.Trips;
using RideShare.Domain.Entities;

namespace RideShare.Application.Mapping;

public static class EntityMappings
{
    public static UserResponse ToResponse(this User user) =>
        new(user.Id, user.FirstName, user.LastName, user.Email, user.CreatedAtUtc);

    public static CityResponse ToResponse(this City city) =>
        new(city.Id, city.Name, city.GridX, city.GridY);

    public static TripResponse ToResponse(this Trip trip) =>
        new(
            trip.Id,
            trip.DriverId,
            trip.OriginCityId,
            trip.DestinationCityId,
            trip.DepartureAtUtc,
            trip.Description,
            trip.SeatCapacity,
            trip.AvailableSeatCount,
            trip.Status,
            trip.CreatedAtUtc,
            trip.UpdatedAtUtc,
            trip.RouteCities.OrderBy(r => r.Sequence).Select(r => r.CityId).ToList());

    public static ParticipationResponse ToResponse(this TripParticipation participation) =>
        new(
            participation.Id,
            participation.TripId,
            participation.PassengerId,
            participation.RequestedSeatCount,
            participation.Status,
            participation.CreatedAtUtc,
            participation.UpdatedAtUtc);
}
