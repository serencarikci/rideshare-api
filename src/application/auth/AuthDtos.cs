namespace RideShare.Application.Auth;

public sealed record RegisterUserRequest(string FirstName, string LastName, string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record UserResponse(Guid Id, string FirstName, string LastName, string Email, DateTime CreatedAtUtc);
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserResponse User);
