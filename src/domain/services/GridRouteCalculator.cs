using RideShare.Domain.Common;
using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Services;

public sealed class GridRouteCalculator
{
    public IReadOnlyList<int> CalculateRoute(int originCityId, int destinationCityId)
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

        var (ox, oy) = IslandGrid.ToCoordinates(originCityId);
        var (dx, dy) = IslandGrid.ToCoordinates(destinationCityId);

        var route = new List<int> { originCityId };
        var x = ox;
        var y = oy;

        while (x != dx)
        {
            x += x < dx ? 1 : -1;
            route.Add(IslandGrid.ToCityId(x, y));
        }

        while (y != dy)
        {
            y += y < dy ? 1 : -1;
            route.Add(IslandGrid.ToCityId(x, y));
        }

        return route;
    }

    public static bool RouteContainsOrderedPair(IReadOnlyList<int> route, int originCityId, int destinationCityId)
    {
        var originIndex = -1;
        var destinationIndex = -1;

        for (var i = 0; i < route.Count; i++)
        {
            if (originIndex < 0 && route[i] == originCityId)
            {
                originIndex = i;
            }
            else if (originIndex >= 0 && route[i] == destinationCityId)
            {
                destinationIndex = i;
                break;
            }
        }

        return originIndex >= 0 && destinationIndex > originIndex;
    }
}
