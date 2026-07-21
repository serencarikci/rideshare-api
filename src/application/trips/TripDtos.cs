using RideShare.Domain.Enums;

namespace RideShare.Application.Trips;

public sealed record CreateTripRequest(
    int OriginCityId,
    int DestinationCityId,
    DateTime DepartureAtUtc,
    string Description,
    int SeatCapacity);

public sealed record UpdateTripRequest(
    int OriginCityId,
    int DestinationCityId,
    DateTime DepartureAtUtc,
    string Description,
    int SeatCapacity);

public sealed record ChangeTripPublicationRequest(bool Publish);

public sealed record TripSummaryResponse(
    Guid Id,
    Guid DriverId,
    int OriginCityId,
    int DestinationCityId,
    DateTime DepartureAtUtc,
    string Description,
    int SeatCapacity,
    int AvailableSeatCount,
    TripStatus Status,
    DateTime CreatedAtUtc);

public sealed record TripResponse(
    Guid Id,
    Guid DriverId,
    int OriginCityId,
    int DestinationCityId,
    DateTime DepartureAtUtc,
    string Description,
    int SeatCapacity,
    int AvailableSeatCount,
    TripStatus Status,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<int> RouteCityIds);

public sealed class TripSearchQuery
{
    public int? OriginCityId { get; set; }
    public int? DestinationCityId { get; set; }
    public DateOnly? DepartureDate { get; set; }
    public TripStatus? Status { get; set; }
    public int? MinimumAvailableSeats { get; set; }
    public string? SortBy { get; set; } = "departureAtUtc";
    public bool SortDescending { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public sealed class RouteSearchQuery
{
    public int OriginCityId { get; set; }
    public int DestinationCityId { get; set; }
    public DateOnly? DepartureDate { get; set; }
    public int? MinimumAvailableSeats { get; set; }
    public string? SortBy { get; set; } = "departureAtUtc";
    public bool SortDescending { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}
