using RideShare.Domain.Enums;

namespace RideShare.Application.Participations;

public sealed record CreateParticipationRequest(int RequestedSeatCount);

public sealed record ParticipationResponse(
    Guid Id,
    Guid TripId,
    Guid PassengerId,
    int RequestedSeatCount,
    ParticipationStatus Status,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
