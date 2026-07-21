using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RideShare.Application.Abstractions;
using RideShare.Application.Mapping;
using RideShare.Domain.Entities;
using RideShare.Domain.Exceptions;

namespace RideShare.Application.Auth;

public sealed class AuthService
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<RegisterUserRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthService(
        IAppDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IDateTimeProvider clock,
        IValidator<RegisterUserRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _clock = clock;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
    {
        await _registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new ConflictException("A user with this email already exists.");
        }

        var user = User.Create(request.FirstName, request.LastName, email, "pending", _clock.UtcNow);
        user.SetPasswordHash(_passwordHasher.Hash(user, request.Password));

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        var (token, expires) = _jwtTokenService.CreateToken(user);
        return new AuthResponse(token, expires, user.ToResponse());
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        await _loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken)
            ?? throw new UnauthorizedAccessException("Invalid email or password.");

        if (!_passwordHasher.Verify(user, request.Password))
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        var (token, expires) = _jwtTokenService.CreateToken(user);
        return new AuthResponse(token, expires, user.ToResponse());
    }

    public async Task<UserResponse> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.ForEntity(nameof(User), userId);

        return user.ToResponse();
    }
}
