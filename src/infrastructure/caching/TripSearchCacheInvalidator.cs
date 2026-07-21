using RideShare.Application.Abstractions;
using RideShare.Application.Common;

namespace RideShare.Infrastructure.Caching;

public sealed class TripSearchCacheInvalidator : ITripSearchCacheInvalidator
{
    private readonly ICacheService _cache;

    public TripSearchCacheInvalidator(ICacheService cache)
    {
        _cache = cache;
    }

    public Task InvalidateAsync(CancellationToken cancellationToken = default) =>
        _cache.RemoveByPrefixAsync(CacheKeys.TRIP_SEARCH_PREFIX, cancellationToken);
}
