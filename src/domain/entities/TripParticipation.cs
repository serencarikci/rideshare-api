using RideShare.Domain.Enums;
using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Entities;

public class TripParticipation
{
    public Guid Id { get; private set; }
    public Guid TripId { get; private set; }
    public Guid PassengerId { get; private set; }
    public int RequestedSeatCount { get; private set; }
    public ParticipationStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public Trip? Trip { get; private set; }
    public User? Passenger { get; private set; }

    private TripParticipation()
    {
    }

    public static TripParticipation Create(Guid tripId, Guid passengerId, int requestedSeatCount, DateTime utcNow)
    {
        if (requestedSeatCount < 1)
        {
            throw new ValidationException("Requested seat count must be at least 1.");
        }

        return new TripParticipation
        {
            Id = Guid.NewGuid(),
            TripId = tripId,
            PassengerId = passengerId,
            RequestedSeatCount = requestedSeatCount,
            Status = ParticipationStatus.Pending,
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };
    }

    public void Accept(DateTime utcNow)
    {
        if (Status != ParticipationStatus.Pending)
        {
            throw new ConflictException("Only pending participations can be accepted.");
        }

        Status = ParticipationStatus.Accepted;
        UpdatedAtUtc = utcNow;
    }

    public void Reject(DateTime utcNow)
    {
        if (Status != ParticipationStatus.Pending)
        {
            throw new ConflictException("Only pending participations can be rejected.");
        }

        Status = ParticipationStatus.Rejected;
        UpdatedAtUtc = utcNow;
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status is not (ParticipationStatus.Pending or ParticipationStatus.Accepted))
        {
            throw new ConflictException("Only pending or accepted participations can be cancelled.");
        }

        Status = ParticipationStatus.Cancelled;
        UpdatedAtUtc = utcNow;
    }
}
