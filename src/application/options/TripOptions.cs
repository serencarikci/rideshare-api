namespace RideShare.Application.Options;

public sealed class TripOptions
{
    public const string SECTION_NAME = "TripConstraints";
    public int MaxSeatCapacity { get; set; } = 8;
    public int MaxDescriptionLength { get; set; } = 500;
}
