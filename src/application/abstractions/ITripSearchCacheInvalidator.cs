namespace RideShare.Application.Abstractions;

public interface ITripSearchCacheInvalidator
{
    Task InvalidateAsync(CancellationToken cancellationToken = default);
}
