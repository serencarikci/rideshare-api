namespace RideShare.Application.Options;

public sealed class JwtOptions
{
    public const string SECTION_NAME = "Jwt";
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 120;
}
