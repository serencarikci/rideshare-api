using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Entities;

public class TripRouteCity
{
    public Guid TripId { get; private set; }
    public int CityId { get; private set; }
    public int Sequence { get; private set; }

    public Trip? Trip { get; private set; }
    public City? City { get; private set; }

    private TripRouteCity()
    {
    }

    public static TripRouteCity Create(Guid tripId, int cityId, int sequence)
    {
        if (sequence < 0)
        {
            throw new ValidationException("Route sequence cannot be negative.");
        }

        return new TripRouteCity
        {
            TripId = tripId,
            CityId = cityId,
            Sequence = sequence
        };
    }
}
