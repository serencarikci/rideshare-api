using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using RideShare.Application.Abstractions;
using RideShare.Domain.Exceptions;

namespace RideShare.Infrastructure.Auth;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue("sub");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid GetRequiredUserId() =>
        UserId ?? throw new ForbiddenException("Authentication is required.");
}
