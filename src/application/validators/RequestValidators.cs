using FluentValidation;
using RideShare.Application.Auth;
using RideShare.Application.Participations;
using RideShare.Application.Trips;
using RideShare.Domain.Common;

namespace RideShare.Application.Validators;

public sealed class RegisterUserRequestValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class CreateTripRequestValidator : AbstractValidator<CreateTripRequest>
{
    public CreateTripRequestValidator()
    {
        RuleFor(x => x.OriginCityId).InclusiveBetween(IslandGrid.MIN_CITY_ID, IslandGrid.MAX_CITY_ID);
        RuleFor(x => x.DestinationCityId).InclusiveBetween(IslandGrid.MIN_CITY_ID, IslandGrid.MAX_CITY_ID);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.SeatCapacity).GreaterThan(0).LessThanOrEqualTo(8);
        RuleFor(x => x).Must(x => x.OriginCityId != x.DestinationCityId)
            .WithMessage("Origin and destination cities must be different.");
    }
}

public sealed class UpdateTripRequestValidator : AbstractValidator<UpdateTripRequest>
{
    public UpdateTripRequestValidator()
    {
        RuleFor(x => x.OriginCityId).InclusiveBetween(IslandGrid.MIN_CITY_ID, IslandGrid.MAX_CITY_ID);
        RuleFor(x => x.DestinationCityId).InclusiveBetween(IslandGrid.MIN_CITY_ID, IslandGrid.MAX_CITY_ID);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.SeatCapacity).GreaterThan(0).LessThanOrEqualTo(8);
        RuleFor(x => x).Must(x => x.OriginCityId != x.DestinationCityId)
            .WithMessage("Origin and destination cities must be different.");
    }
}

public sealed class CreateParticipationRequestValidator : AbstractValidator<CreateParticipationRequest>
{
    public CreateParticipationRequestValidator()
    {
        RuleFor(x => x.RequestedSeatCount).GreaterThan(0).LessThanOrEqualTo(8);
    }
}
