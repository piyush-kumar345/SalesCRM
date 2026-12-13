using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using SalesCRM.Application.Interfaces;

namespace SalesCRM.API.Services;

/// <summary>
/// Resolves authenticated user identity and roles from HttpContext.User claims.
/// </summary>
public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var rawId = User?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                     ?? User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(rawId, out var userId) ? userId : null;
        }
    }

    public string? Email =>
        User?.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? User?.FindFirstValue(ClaimTypes.Email);

    public string? Role =>
        User?.FindFirstValue("role")
        ?? User?.FindFirstValue(ClaimTypes.Role);

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(string roleName) => User?.IsInRole(roleName) ?? false;
}
