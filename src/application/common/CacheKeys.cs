namespace RideShare.Application.Common;

public static class CacheKeys
{
    public const string PREFIX = "rideshare:v1:";
    public const string CITIES_ALL = PREFIX + "cities:all";
    public static string City(int id) => $"{PREFIX}cities:{id}";
    public const string TRIP_SEARCH_PREFIX = PREFIX + "trips:search:";
    public static string TripSearch(string hash) => TRIP_SEARCH_PREFIX + hash;
}
