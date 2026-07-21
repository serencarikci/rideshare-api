using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using RideShare.Application.Auth;
using RideShare.Application.Cities;
using RideShare.Application.Participations;
using RideShare.Application.Trips;
using RideShare.Domain.Services;

namespace RideShare.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<GridRouteCalculator>();
        services.AddScoped<AuthService>();
        services.AddScoped<CityService>();
        services.AddScoped<TripService>();
        services.AddScoped<ParticipationService>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        return services;
    }
}
