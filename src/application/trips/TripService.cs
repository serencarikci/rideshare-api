using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RideShare.Application.Abstractions;
using RideShare.Application.Common;
using RideShare.Application.Mapping;
using RideShare.Application.Options;
using RideShare.Domain.Entities;
using RideShare.Domain.Enums;
using RideShare.Domain.Exceptions;
using RideShare.Domain.Services;
using DomainValidationException = RideShare.Domain.Exceptions.ValidationException;

namespace RideShare.Application.Trips;

public sealed class TripService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ICacheService _cache;
    private readonly ITripSearchCacheInvalidator _cacheInvalidator;
    private readonly GridRouteCalculator _routeCalculator;
    private readonly TripOptions _tripOptions;
    private readonly PaginationOptions _paginationOptions;
    private readonly CacheOptions _cacheOptions;
    private readonly IValidator<CreateTripRequest> _createValidator;
    private readonly IValidator<UpdateTripRequest> _updateValidator;

    public TripService(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        ICacheService cache,
        ITripSearchCacheInvalidator cacheInvalidator,
        GridRouteCalculator routeCalculator,
        IOptions<TripOptions> tripOptions,
        IOptions<PaginationOptions> paginationOptions,
        IOptions<CacheOptions> cacheOptions,
        IValidator<CreateTripRequest> createValidator,
        IValidator<UpdateTripRequest> updateValidator)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _cache = cache;
        _cacheInvalidator = cacheInvalidator;
        _routeCalculator = routeCalculator;
        _tripOptions = tripOptions.Value;
        _paginationOptions = paginationOptions.Value;
        _cacheOptions = cacheOptions.Value;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<TripResponse> CreateAsync(CreateTripRequest request, CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);
        var driverId = _currentUser.GetRequiredUserId();

        await EnsureCitiesExistAsync(request.OriginCityId, request.DestinationCityId, cancellationToken);

        var route = _routeCalculator.CalculateRoute(request.OriginCityId, request.DestinationCityId);
        var trip = Trip.Create(
            driverId,
            request.OriginCityId,
            request.DestinationCityId,
            request.DepartureAtUtc,
            request.Description,
            request.SeatCapacity,
            _tripOptions.MaxSeatCapacity,
            _tripOptions.MaxDescriptionLength,
            _clock.UtcNow,
            route);

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);

        return trip.ToResponse();
    }

    public async Task<TripResponse> GetByIdAsync(Guid tripId, CancellationToken cancellationToken = default)
    {
        var trip = await _db.Trips.AsNoTracking()
            .Include(t => t.RouteCities)
            .FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);

        return trip.ToResponse();
    }

    public async Task<PagedResponse<TripSummaryResponse>> SearchAsync(TripSearchQuery query, CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize, _paginationOptions);
        var cacheKey = CacheKeys.TripSearch(ComputeHash(new { kind = "exact", query, page, pageSize }));

        var cached = await _cache.GetAsync<PagedResponse<TripSummaryResponse>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var trips = _db.Trips.AsNoTracking().AsQueryable();

        if (query.OriginCityId is not null)
        {
            trips = trips.Where(t => t.OriginCityId == query.OriginCityId);
        }

        if (query.DestinationCityId is not null)
        {
            trips = trips.Where(t => t.DestinationCityId == query.DestinationCityId);
        }

        trips = ApplyDepartureDateFilter(trips, query.DepartureDate);
        trips = query.Status is not null
            ? trips.Where(t => t.Status == query.Status)
            : trips.Where(t => t.Status == TripStatus.Published);
        trips = ApplyMinimumSeatsFilter(trips, query.MinimumAvailableSeats);
        trips = ApplySort(trips, query.SortBy, query.SortDescending);

        return await MaterializePagedAsync(trips, page, pageSize, cacheKey, cancellationToken);
    }

    public async Task<PagedResponse<TripSummaryResponse>> RouteSearchAsync(RouteSearchQuery query, CancellationToken cancellationToken = default)
    {
        if (query.OriginCityId == query.DestinationCityId)
        {
            throw new DomainValidationException("Origin and destination cities must be different.");
        }

        var (page, pageSize) = PaginationHelper.Normalize(query.Page, query.PageSize, _paginationOptions);
        var cacheKey = CacheKeys.TripSearch(ComputeHash(new { kind = "route", query, page, pageSize }));

        var cached = await _cache.GetAsync<PagedResponse<TripSummaryResponse>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var trips = _db.Trips.AsNoTracking()
            .Where(t => t.Status == TripStatus.Published)
            .Where(t => t.RouteCities.Any(r => r.CityId == query.OriginCityId)
                        && t.RouteCities.Any(r => r.CityId == query.DestinationCityId
                            && t.RouteCities.Any(o => o.CityId == query.OriginCityId && o.Sequence < r.Sequence)));

        trips = ApplyDepartureDateFilter(trips, query.DepartureDate);
        trips = ApplyMinimumSeatsFilter(trips, query.MinimumAvailableSeats);
        trips = ApplySort(trips, query.SortBy, query.SortDescending);

        return await MaterializePagedAsync(trips, page, pageSize, cacheKey, cancellationToken);
    }

    public async Task<TripResponse> UpdateAsync(Guid tripId, UpdateTripRequest request, CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        var userId = _currentUser.GetRequiredUserId();

        var trip = await _db.Trips
            .Include(t => t.RouteCities)
            .FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);

        trip.EnsureDriver(userId);
        await EnsureCitiesExistAsync(request.OriginCityId, request.DestinationCityId, cancellationToken);

        var route = _routeCalculator.CalculateRoute(request.OriginCityId, request.DestinationCityId);
        trip.Update(
            request.OriginCityId,
            request.DestinationCityId,
            request.DepartureAtUtc,
            request.Description,
            request.SeatCapacity,
            _tripOptions.MaxSeatCapacity,
            _tripOptions.MaxDescriptionLength,
            _clock.UtcNow,
            route);

        await DbConcurrency.SaveChangesAsync(_db, cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);
        return trip.ToResponse();
    }

    public async Task ChangePublicationAsync(Guid tripId, ChangeTripPublicationRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        var trip = await _db.Trips
            .Include(t => t.RouteCities)
            .FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);

        trip.EnsureDriver(userId);

        if (request.Publish)
        {
            trip.Publish(_clock.UtcNow);
        }
        else
        {
            trip.Unpublish(_clock.UtcNow);
        }

        await DbConcurrency.SaveChangesAsync(_db, cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid tripId, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);

        trip.EnsureDriver(userId);
        trip.Cancel(_clock.UtcNow);

        await DbConcurrency.SaveChangesAsync(_db, cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);
    }

    private async Task EnsureCitiesExistAsync(int originCityId, int destinationCityId, CancellationToken cancellationToken)
    {
        if (originCityId == destinationCityId)
        {
            throw new DomainValidationException("Origin and destination cities must be different.");
        }

        if (!await _db.Cities.AnyAsync(c => c.Id == originCityId, cancellationToken))
        {
            throw new DomainValidationException($"Origin city '{originCityId}' does not exist.");
        }

        if (!await _db.Cities.AnyAsync(c => c.Id == destinationCityId, cancellationToken))
        {
            throw new DomainValidationException($"Destination city '{destinationCityId}' does not exist.");
        }
    }

    private async Task<PagedResponse<TripSummaryResponse>> MaterializePagedAsync(
        IQueryable<Trip> trips,
        int page,
        int pageSize,
        string cacheKey,
        CancellationToken cancellationToken)
    {
        var total = await trips.CountAsync(cancellationToken);
        var items = await trips
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TripSummaryResponse(
                t.Id,
                t.DriverId,
                t.OriginCityId,
                t.DestinationCityId,
                t.DepartureAtUtc,
                t.Description,
                t.SeatCapacity,
                t.AvailableSeatCount,
                t.Status,
                t.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var response = new PagedResponse<TripSummaryResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };

        await _cache.SetAsync(cacheKey, response, TimeSpan.FromMinutes(_cacheOptions.TripSearchMinutes), cancellationToken);
        return response;
    }

    private static IQueryable<Trip> ApplyDepartureDateFilter(IQueryable<Trip> trips, DateOnly? departureDate)
    {
        if (departureDate is null)
        {
            return trips;
        }

        var start = DateTime.SpecifyKind(departureDate.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var end = start.AddDays(1);
        return trips.Where(t => t.DepartureAtUtc >= start && t.DepartureAtUtc < end);
    }

    private static IQueryable<Trip> ApplyMinimumSeatsFilter(IQueryable<Trip> trips, int? minimumAvailableSeats) =>
        minimumAvailableSeats is null
            ? trips
            : trips.Where(t => t.AvailableSeatCount >= minimumAvailableSeats);

    private static IQueryable<Trip> ApplySort(IQueryable<Trip> trips, string? sortBy, bool descending) =>
        (sortBy?.ToLowerInvariant()) switch
        {
            "createdatutc" => descending
                ? trips.OrderByDescending(t => t.CreatedAtUtc)
                : trips.OrderBy(t => t.CreatedAtUtc),
            _ => descending
                ? trips.OrderByDescending(t => t.DepartureAtUtc)
                : trips.OrderBy(t => t.DepartureAtUtc)
        };

    private static string ComputeHash(object value)
    {
        var json = JsonSerializer.Serialize(value);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash);
    }
}
