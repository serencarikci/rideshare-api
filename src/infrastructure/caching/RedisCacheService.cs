using System.Text.Json;
using Microsoft.Extensions.Logging;
using RideShare.Application.Abstractions;
using StackExchange.Redis;

namespace RideShare.Infrastructure.Caching;

public sealed class RedisCacheService : ICacheService
{
    private static readonly JsonSerializerOptions JSON_OPTIONS = new(JsonSerializerDefaults.Web);
    private readonly IConnectionMultiplexer? _mux;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly bool _enabled;

    public RedisCacheService(IConnectionMultiplexer? mux, ILogger<RedisCacheService> logger, bool enabled)
    {
        _mux = mux;
        _logger = logger;
        _enabled = enabled && mux is not null;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (!_enabled)
        {
            return default;
        }

        try
        {
            var db = _mux!.GetDatabase();
            var value = await db.StringGetAsync(key);
            if (value.IsNullOrEmpty)
            {
                return default;
            }

            return JsonSerializer.Deserialize<T>((string)value!, JSON_OPTIONS);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis GET failed for key {CacheKey}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan expiration, CancellationToken cancellationToken = default)
    {
        if (!_enabled)
        {
            return;
        }

        try
        {
            var db = _mux!.GetDatabase();
            var payload = JsonSerializer.Serialize(value, JSON_OPTIONS);
            await db.StringSetAsync(key, payload, expiration);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis SET failed for key {CacheKey}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!_enabled)
        {
            return;
        }

        try
        {
            var db = _mux!.GetDatabase();
            await db.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis DELETE failed for key {CacheKey}", key);
        }
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        if (!_enabled)
        {
            return;
        }

        try
        {
            foreach (var endpoint in _mux!.GetEndPoints())
            {
                var server = _mux.GetServer(endpoint);
                var db = _mux.GetDatabase();
                await foreach (var key in server.KeysAsync(pattern: prefix + "*"))
                {
                    await db.KeyDeleteAsync(key);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis REMOVE BY PREFIX failed for prefix {CachePrefix}", prefix);
        }
    }
}

public sealed class NullCacheService : ICacheService
{
    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) => Task.FromResult<T?>(default);
    public Task SetAsync<T>(string key, T value, TimeSpan expiration, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
