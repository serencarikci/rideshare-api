namespace RideShare.Domain.Common;

public static class IslandGrid
{
    public const int COLUMNS = 20;
    public const int ROWS = 10;
    public const int CITY_COUNT = COLUMNS * ROWS;
    public const int MIN_CITY_ID = 1;
    public const int MAX_CITY_ID = CITY_COUNT;

    public static (int GridX, int GridY) ToCoordinates(int cityId)
    {
        if (cityId is < MIN_CITY_ID or > MAX_CITY_ID)
        {
            throw new ArgumentOutOfRangeException(nameof(cityId), $"City id must be between {MIN_CITY_ID} and {MAX_CITY_ID}.");
        }

        var zeroBased = cityId - 1;
        return (zeroBased % COLUMNS, zeroBased / COLUMNS);
    }

    public static int ToCityId(int gridX, int gridY)
    {
        if (gridX is < 0 or >= COLUMNS)
        {
            throw new ArgumentOutOfRangeException(nameof(gridX));
        }

        if (gridY is < 0 or >= ROWS)
        {
            throw new ArgumentOutOfRangeException(nameof(gridY));
        }

        return gridY * COLUMNS + gridX + 1;
    }

    public static bool IsValidCityId(int cityId) => cityId is >= MIN_CITY_ID and <= MAX_CITY_ID;

    public static string DefaultCityName(int cityId)
    {
        var (x, y) = ToCoordinates(cityId);
        return $"City-{cityId:D3} ({x},{y})";
    }
}
