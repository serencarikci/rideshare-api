using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RideShare.Application.Abstractions;
using RideShare.Application.Options;
using RideShare.Infrastructure.Auth;
using RideShare.Infrastructure.Caching;
using RideShare.Infrastructure.Persistence;
using StackExchange.Redis;

namespace RideShare.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptionsWithValidation(configuration);

        var database = configuration.GetSection(DatabaseOptions.SECTION_NAME).Get<DatabaseOptions>()
            ?? throw new InvalidOperationException("Database configuration is missing.");

        if (string.IsNullOrWhiteSpace(database.ConnectionString))
        {
            throw new InvalidOperationException("Database:ConnectionString is required.");
        }

        services.AddDbContext<RideShareDbContext>(options =>
            options.UseNpgsql(database.ConnectionString));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<RideShareDbContext>());
        services.AddHttpContextAccessor();
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IPasswordHasher, PasswordHasherService>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<ITripSearchCacheInvalidator, TripSearchCacheInvalidator>();

        AddRedis(services, configuration);
        AddJwtAuth(services, configuration);

        return services;
    }

    private static void AddOptionsWithValidation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SECTION_NAME))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "Database connection string is required.")
            .ValidateOnStart();

        services.AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SECTION_NAME))
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SECTION_NAME))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.SigningKey) && o.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters.")
            .ValidateOnStart();

        services.AddOptions<TripOptions>().Bind(configuration.GetSection(TripOptions.SECTION_NAME)).ValidateOnStart();
        services.AddOptions<PaginationOptions>().Bind(configuration.GetSection(PaginationOptions.SECTION_NAME)).ValidateOnStart();
        services.AddOptions<CacheOptions>().Bind(configuration.GetSection(CacheOptions.SECTION_NAME)).ValidateOnStart();
        services.AddOptions<RateLimitingOptions>().Bind(configuration.GetSection(RateLimitingOptions.SECTION_NAME)).ValidateOnStart();
    }

    private static void AddRedis(IServiceCollection services, IConfiguration configuration)
    {
        var redisOptions = configuration.GetSection(RedisOptions.SECTION_NAME).Get<RedisOptions>() ?? new RedisOptions();

        if (!redisOptions.Enabled)
        {
            services.AddSingleton<ICacheService, NullCacheService>();
            return;
        }

        services.AddSingleton<ICacheService>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<RedisCacheService>>();
            try
            {
                var mux = ConnectionMultiplexer.Connect(redisOptions.ConnectionString);
                return new RedisCacheService(mux, logger, enabled: true);
            }
            catch (Exception ex)
            {
                sp.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Redis")
                    .LogWarning(ex, "Redis connection failed at startup; continuing without cache.");
                return new NullCacheService();
            }
        });
    }

    private static void AddJwtAuth(IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SECTION_NAME).Get<JwtOptions>()
            ?? throw new InvalidOperationException("Jwt configuration is missing.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddAuthorization();
    }
}
