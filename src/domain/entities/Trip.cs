using RideShare.Domain.Common;
using RideShare.Domain.Enums;
using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Entities;

public class Trip
{
    private readonly List<TripRouteCity> _routeCities = [];
    private readonly List<TripParticipation> _participations = [];

    public Guid Id { get; private set; }
    public Guid DriverId { get; private set; }
    public int OriginCityId { get; private set; }
    public int DestinationCityId { get; private set; }
    public DateTime DepartureAtUtc { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public int SeatCapacity { get; private set; }
    public int AvailableSeatCount { get; private set; }
    public TripStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public uint ConcurrencyToken { get; private set; }

    public User? Driver { get; private set; }
    public City? OriginCity { get; private set; }
    public City? DestinationCity { get; private set; }
    public IReadOnlyCollection<TripRouteCity> RouteCities => _routeCities;
    public IReadOnlyCollection<TripParticipation> Participations => _participations;

    private Trip()
    {
    }

    public static Trip Create(
        Guid driverId,
        int originCityId,
        int destinationCityId,
        DateTime departureAtUtc,
        string description,
        int seatCapacity,
        int maxSeatCapacity,
        int maxDescriptionLength,
        DateTime utcNow,
        IReadOnlyList<int> routeCityIds)
    {
        ValidateCities(originCityId, destinationCityId);
        ValidateDeparture(departureAtUtc, utcNow);
        ValidateDescription(description, maxDescriptionLength);
        ValidateSeatCapacity(seatCapacity, maxSeatCapacity);

        if (routeCityIds.Count < 2 || routeCityIds[0] != originCityId || routeCityIds[^1] != destinationCityId)
        {
            throw new ValidationException("Route must start at origin and end at destination.");
        }

        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            DriverId = driverId,
            OriginCityId = originCityId,
            DestinationCityId = destinationCityId,
            DepartureAtUtc = DateTime.SpecifyKind(departureAtUtc, DateTimeKind.Utc),
            Description = description.Trim(),
            SeatCapacity = seatCapacity,
            AvailableSeatCount = seatCapacity,
            Status = TripStatus.Draft,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        trip.ReplaceRoute(routeCityIds);
        return trip;
    }

    public void Update(
        int originCityId,
        int destinationCityId,
        DateTime departureAtUtc,
        string description,
        int seatCapacity,
        int maxSeatCapacity,
        int maxDescriptionLength,
        DateTime utcNow,
        IReadOnlyList<int> routeCityIds)
    {
        EnsureDriverEditable();
        ValidateCities(originCityId, destinationCityId);
        ValidateDeparture(departureAtUtc, utcNow);
        ValidateDescription(description, maxDescriptionLength);
        ValidateSeatCapacity(seatCapacity, maxSeatCapacity);

        var reservedSeats = SeatCapacity - AvailableSeatCount;
        if (seatCapacity < reservedSeats)
        {
            throw new ConflictException($"Seat capacity cannot be less than already accepted seats ({reservedSeats}).");
        }

        OriginCityId = originCityId;
        DestinationCityId = destinationCityId;
        DepartureAtUtc = DateTime.SpecifyKind(departureAtUtc, DateTimeKind.Utc);
        Description = description.Trim();
        SeatCapacity = seatCapacity;
        AvailableSeatCount = seatCapacity - reservedSeats;
        UpdatedAtUtc = utcNow;
        ReplaceRoute(routeCityIds);
    }

    public void Publish(DateTime utcNow)
    {
        if (Status is TripStatus.Cancelled or TripStatus.Completed)
        {
            throw new ConflictException("Cancelled or completed trips cannot be published.");
        }

        if (Status is not (TripStatus.Draft or TripStatus.Unpublished))
        {
            throw new ConflictException($"Trip in status '{Status}' cannot be published.");
        }

        if (DepartureAtUtc <= utcNow)
        {
            throw new ConflictException("Cannot publish a trip with a past departure time.");
        }

        if (_routeCities.Count < 2)
        {
            throw new ConflictException("Trip must have a valid route before publishing.");
        }

        if (SeatCapacity < 1 || AvailableSeatCount < 0 || AvailableSeatCount > SeatCapacity)
        {
            throw new ConflictException("Trip capacity is invalid.");
        }

        Status = TripStatus.Published;
        UpdatedAtUtc = utcNow;
    }

    public void Unpublish(DateTime utcNow)
    {
        if (Status != TripStatus.Published)
        {
            throw new ConflictException("Only published trips can be unpublished.");
        }

        Status = TripStatus.Unpublished;
        UpdatedAtUtc = utcNow;
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status is TripStatus.Cancelled or TripStatus.Completed)
        {
            throw new ConflictException($"Trip in status '{Status}' cannot be cancelled.");
        }

        Status = TripStatus.Cancelled;
        UpdatedAtUtc = utcNow;
    }

    public TripParticipation RequestParticipation(Guid passengerId, int requestedSeatCount, DateTime utcNow)
    {
        if (Status != TripStatus.Published)
        {
            throw new ConflictException("Participation can only be requested for published trips.");
        }

        if (passengerId == DriverId)
        {
            throw new ForbiddenException("A driver cannot participate in their own trip.");
        }

        if (requestedSeatCount < 1)
        {
            throw new ValidationException("Requested seat count must be at least 1.");
        }

        if (_participations.Any(p =>
                p.PassengerId == passengerId &&
                p.Status is ParticipationStatus.Pending or ParticipationStatus.Accepted))
        {
            throw new ConflictException("Passenger already has an active participation for this trip.");
        }

        var acceptedSeats = _participations
            .Where(p => p.Status == ParticipationStatus.Accepted)
            .Sum(p => p.RequestedSeatCount);

        if (acceptedSeats >= SeatCapacity)
        {
            throw new ConflictException("Not enough available seats for this request.");
        }

        var participation = TripParticipation.Create(Id, passengerId, requestedSeatCount, utcNow);
        _participations.Add(participation);
        UpdatedAtUtc = utcNow;
        return participation;
    }

    public void AcceptParticipation(Guid participationId, Guid actorUserId, DateTime utcNow)
    {
        EnsureDriver(actorUserId);
        var participation = GetParticipation(participationId);

        if (participation.Status != ParticipationStatus.Pending)
        {
            throw new ConflictException("Only pending participations can be accepted.");
        }

        if (participation.RequestedSeatCount > AvailableSeatCount)
        {
            throw new ConflictException("Not enough available seats to accept this participation.");
        }

        participation.Accept(utcNow);
        AvailableSeatCount -= participation.RequestedSeatCount;
        UpdatedAtUtc = utcNow;
    }

    public void RejectParticipation(Guid participationId, Guid actorUserId, DateTime utcNow)
    {
        EnsureDriver(actorUserId);
        var participation = GetParticipation(participationId);

        if (participation.Status != ParticipationStatus.Pending)
        {
            throw new ConflictException("Only pending participations can be rejected.");
        }

        participation.Reject(utcNow);
        UpdatedAtUtc = utcNow;
    }

    public void CancelParticipation(Guid participationId, Guid actorUserId, DateTime utcNow)
    {
        var participation = GetParticipation(participationId);

        if (participation.PassengerId != actorUserId)
        {
            throw new ForbiddenException("Only the passenger can cancel their participation.");
        }

        if (participation.Status is not (ParticipationStatus.Pending or ParticipationStatus.Accepted))
        {
            throw new ConflictException("Only pending or accepted participations can be cancelled.");
        }

        var wasAccepted = participation.Status == ParticipationStatus.Accepted;
        participation.Cancel(utcNow);

        if (wasAccepted)
        {
            AvailableSeatCount = Math.Min(SeatCapacity, AvailableSeatCount + participation.RequestedSeatCount);
        }

        UpdatedAtUtc = utcNow;
    }

    public void EnsureDriver(Guid userId)
    {
        if (DriverId != userId)
        {
            throw new ForbiddenException("Only the trip driver can perform this operation.");
        }
    }

    private void EnsureDriverEditable()
    {
        if (Status is TripStatus.Cancelled or TripStatus.Completed)
        {
            throw new ConflictException($"Trip in status '{Status}' cannot be updated.");
        }
    }

    private TripParticipation GetParticipation(Guid participationId) =>
        _participations.FirstOrDefault(p => p.Id == participationId)
        ?? throw NotFoundException.ForEntity(nameof(TripParticipation), participationId);

    private void ReplaceRoute(IReadOnlyList<int> routeCityIds)
    {
        _routeCities.Clear();
        for (var i = 0; i < routeCityIds.Count; i++)
        {
            _routeCities.Add(TripRouteCity.Create(Id, routeCityIds[i], i));
        }
    }

    private static void ValidateCities(int originCityId, int destinationCityId)
    {
        if (!IslandGrid.IsValidCityId(originCityId))
        {
            throw new ValidationException($"Invalid origin city id: {originCityId}.");
        }

        if (!IslandGrid.IsValidCityId(destinationCityId))
        {
            throw new ValidationException($"Invalid destination city id: {destinationCityId}.");
        }

        if (originCityId == destinationCityId)
        {
            throw new ValidationException("Origin and destination cities must be different.");
        }
    }

    private static void ValidateDeparture(DateTime departureAtUtc, DateTime utcNow)
    {
        if (departureAtUtc.Kind == DateTimeKind.Unspecified)
        {
            departureAtUtc = DateTime.SpecifyKind(departureAtUtc, DateTimeKind.Utc);
        }

        if (departureAtUtc <= utcNow)
        {
            throw new ValidationException("Departure time must be in the future.");
        }
    }

    private static void ValidateDescription(string description, int maxDescriptionLength)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ValidationException("Description is required.");
        }

        if (description.Trim().Length > maxDescriptionLength)
        {
            throw new ValidationException($"Description cannot exceed {maxDescriptionLength} characters.");
        }
    }

    private static void ValidateSeatCapacity(int seatCapacity, int maxSeatCapacity)
    {
        if (seatCapacity < 1)
        {
            throw new ValidationException("Seat capacity must be greater than zero.");
        }

        if (seatCapacity > maxSeatCapacity)
        {
            throw new ValidationException($"Seat capacity cannot exceed {maxSeatCapacity}.");
        }
    }
}
