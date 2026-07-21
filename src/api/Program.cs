using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using RideShare.Api.Endpoints;
using RideShare.Api.Middleware;
using RideShare.Application;
using RideShare.Application.Options;
using RideShare.Infrastructure;
using RideShare.Infrastructure.Persistence;
using RideShare.Infrastructure.Seeding;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "RideShare.Api")
        .WriteTo.Console());

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "RideShare API",
            Version = "v1",
            Description = "Production-oriented ride-sharing REST API with grid route search and concurrency-safe seat allocation."
        });

        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "JWT Authorization header using the Bearer scheme."
        });

        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    var rateOptions = builder.Configuration.GetSection(RateLimitingOptions.SECTION_NAME).Get<RateLimitingOptions>()
        ?? new RateLimitingOptions();

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter("auth", limiter =>
        {
            limiter.PermitLimit = rateOptions.AuthPermitLimit;
            limiter.Window = TimeSpan.FromSeconds(rateOptions.AuthWindowSeconds);
            limiter.QueueLimit = 0;
        });
        options.AddFixedWindowLimiter("search", limiter =>
        {
            limiter.PermitLimit = rateOptions.SearchPermitLimit;
            limiter.Window = TimeSpan.FromSeconds(rateOptions.SearchWindowSeconds);
            limiter.QueueLimit = 0;
        });
        options.AddFixedWindowLimiter("participation", limiter =>
        {
            limiter.PermitLimit = rateOptions.ParticipationPermitLimit;
            limiter.Window = TimeSpan.FromSeconds(rateOptions.ParticipationWindowSeconds);
            limiter.QueueLimit = 0;
        });
    });

    var dbConnection = builder.Configuration.GetSection(DatabaseOptions.SECTION_NAME)["ConnectionString"]
        ?? throw new InvalidOperationException("Database connection string is required.");
    var redisConnection = builder.Configuration.GetSection(RedisOptions.SECTION_NAME)["ConnectionString"] ?? "localhost:6379";
    var redisEnabled = builder.Configuration.GetSection(RedisOptions.SECTION_NAME).GetValue("Enabled", true);

    var healthChecks = builder.Services.AddHealthChecks()
        .AddNpgSql(dbConnection, name: "postgres", tags: ["ready"]);

    if (redisEnabled)
    {
        healthChecks.AddRedis(redisConnection, name: "redis", tags: ["ready"], failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded);
    }

    var app = builder.Build();

    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<ExceptionHandlingMiddleware>();
    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("UserId", httpContext.User.Identity?.Name ?? "anonymous");
            if (httpContext.Request.Headers.TryGetValue(CorrelationIdMiddleware.HEADER_NAME, out var correlationId))
            {
                diagnosticContext.Set("CorrelationId", correlationId.ToString());
            }
        };
    });

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "RideShare API v1"));
    }

    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapHealthChecks("/health/live", new HealthCheckOptions
    {
        Predicate = _ => false
    });

    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready")
    });

    app.MapApiEndpoints();

    await InitializeDatabaseAsync(app);

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var dbOptions = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<DatabaseOptions>>().Value;
    var db = scope.ServiceProvider.GetRequiredService<RideShareDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    if (app.Environment.IsDevelopment() || dbOptions.ApplyMigrationsOnStartup)
    {
        logger.LogInformation("Applying EF Core migrations...");
        await db.Database.MigrateAsync();
    }

    await DevelopmentDataSeeder.SeedAsync(app.Services);
}

public partial class Program;
