namespace RideShare.Application.Options;

public sealed class DatabaseOptions
{
    public const string SECTION_NAME = "Database";
    public string ConnectionString { get; set; } = string.Empty;
    public bool ApplyMigrationsOnStartup { get; set; }
    public bool SeedDevelopmentData { get; set; }
}
