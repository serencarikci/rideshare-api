using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RideShare.Application.Abstractions;
using RideShare.Application.Common;
using RideShare.Application.Mapping;
using RideShare.Domain.Entities;
using RideShare.Domain.Exceptions;

namespace RideShare.Application.Participations;

public sealed class ParticipationService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ITripSearchCacheInvalidator _cacheInvalidator;
    private readonly IValidator<CreateParticipationRequest> _validator;

    public ParticipationService(
        IAppDbContext db,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        ITripSearchCacheInvalidator cacheInvalidator,
        IValidator<CreateParticipationRequest> validator)
    {
        _db = db;
        _currentUser = currentUser;
        _clock = clock;
        _cacheInvalidator = cacheInvalidator;
        _validator = validator;
    }

    public async Task<ParticipationResponse> RequestAsync(
        Guid tripId,
        CreateParticipationRequest request,
        CancellationToken cancellationToken = default)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);
        var passengerId = _currentUser.GetRequiredUserId();

        var trip = await LoadTripForUpdateAsync(tripId, cancellationToken);
        var participation = trip.RequestParticipation(passengerId, request.RequestedSeatCount, _clock.UtcNow);
        if (_db is DbContext dbContext)
        {
            dbContext.Entry(participation).State = EntityState.Added;
        }

        await SaveAsync(cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);
        return participation.ToResponse();
    }

    public async Task<IReadOnlyList<ParticipationResponse>> ListByTripAsync(
        Guid tripId,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);

        if (trip.DriverId != userId)
        {
            throw new ForbiddenException("Only the trip driver can list participations.");
        }

        var items = await _db.TripParticipations.AsNoTracking()
            .Where(p => p.TripId == tripId)
            .OrderBy(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return items.Select(p => p.ToResponse()).ToList();
    }

    public async Task AcceptAsync(Guid tripId, Guid participationId, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        await ExecuteWithConcurrencyRetryAsync(async () =>
        {
            var trip = await LoadTripForUpdateAsync(tripId, cancellationToken);
            trip.AcceptParticipation(participationId, userId, _clock.UtcNow);
            await SaveAsync(cancellationToken);
        }, cancellationToken);

        await _cacheInvalidator.InvalidateAsync(cancellationToken);
    }

    public async Task RejectAsync(Guid tripId, Guid participationId, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        var trip = await LoadTripForUpdateAsync(tripId, cancellationToken);
        trip.RejectParticipation(participationId, userId, _clock.UtcNow);
        await SaveAsync(cancellationToken);
        await _cacheInvalidator.InvalidateAsync(cancellationToken);
    }

    public async Task CancelAsync(Guid tripId, Guid participationId, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId();
        await ExecuteWithConcurrencyRetryAsync(async () =>
        {
            var trip = await LoadTripForUpdateAsync(tripId, cancellationToken);
            if (trip.Participations.All(p => p.Id != participationId))
            {
                throw NotFoundException.ForEntity(nameof(TripParticipation), participationId);
            }

            trip.CancelParticipation(participationId, userId, _clock.UtcNow);
            await SaveAsync(cancellationToken);
        }, cancellationToken);

        await _cacheInvalidator.InvalidateAsync(cancellationToken);
    }

    private async Task<Trip> LoadTripForUpdateAsync(Guid tripId, CancellationToken cancellationToken)
    {
        return await _db.Trips
            .Include(t => t.Participations)
            .FirstOrDefaultAsync(t => t.Id == tripId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(Trip), tripId);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await DbConcurrency.SaveChangesAsync(_db, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ConflictException(ex.InnerException?.Message ?? ex.Message);
        }
    }

    private async Task ExecuteWithConcurrencyRetryAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        const int MAX_ATTEMPTS = 3;
        for (var attempt = 1; attempt <= MAX_ATTEMPTS; attempt++)
        {
            try
            {
                await action();
                return;
            }
            catch (ConcurrencyException) when (attempt < MAX_ATTEMPTS)
            {
                _db.ClearChangeTracker();
            }
        }
    }
}
