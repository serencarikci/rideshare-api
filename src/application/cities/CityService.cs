using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RideShare.Application.Abstractions;
using RideShare.Application.Common;
using RideShare.Application.Mapping;
using RideShare.Application.Options;
using RideShare.Domain.Entities;
using RideShare.Domain.Exceptions;

namespace RideShare.Application.Cities;

public sealed class CityService
{
    private readonly IAppDbContext _db;
    private readonly ICacheService _cache;
    private readonly CacheOptions _cacheOptions;

    public CityService(IAppDbContext db, ICacheService cache, IOptions<CacheOptions> cacheOptions)
    {
        _db = db;
        _cache = cache;
        _cacheOptions = cacheOptions.Value;
    }

    public async Task<IReadOnlyList<CityResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAsync<List<CityResponse>>(CacheKeys.CITIES_ALL, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var cities = await _db.Cities.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CityResponse(c.Id, c.Name, c.GridX, c.GridY))
            .ToListAsync(cancellationToken);

        await _cache.SetAsync(
            CacheKeys.CITIES_ALL,
            cities,
            TimeSpan.FromMinutes(_cacheOptions.CityListMinutes),
            cancellationToken);

        return cities;
    }

    public async Task<CityResponse> GetByIdAsync(int cityId, CancellationToken cancellationToken = default)
    {
        var key = CacheKeys.City(cityId);
        var cached = await _cache.GetAsync<CityResponse>(key, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var city = await _db.Cities.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cityId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(City), cityId);

        var response = city.ToResponse();
        await _cache.SetAsync(key, response, TimeSpan.FromMinutes(_cacheOptions.CityItemMinutes), cancellationToken);
        return response;
    }
}
