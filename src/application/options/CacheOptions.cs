namespace RideShare.Application.Options;

public sealed class CacheOptions
{
    public const string SECTION_NAME = "Cache";
    public int CityListMinutes { get; set; } = 60;
    public int CityItemMinutes { get; set; } = 60;
    public int TripSearchMinutes { get; set; } = 2;
}
