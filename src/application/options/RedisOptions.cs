namespace RideShare.Application.Options;

public sealed class RedisOptions
{
    public const string SECTION_NAME = "Redis";
    public string ConnectionString { get; set; } = "localhost:6379";
    public bool Enabled { get; set; } = true;
}
