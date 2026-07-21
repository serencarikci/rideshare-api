namespace RideShare.Application.Options;

public sealed class RateLimitingOptions
{
    public const string SECTION_NAME = "RateLimiting";
    public int AuthPermitLimit { get; set; } = 20;
    public int AuthWindowSeconds { get; set; } = 60;
    public int SearchPermitLimit { get; set; } = 60;
    public int SearchWindowSeconds { get; set; } = 60;
    public int ParticipationPermitLimit { get; set; } = 30;
    public int ParticipationWindowSeconds { get; set; } = 60;
}
