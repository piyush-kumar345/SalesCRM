using SalesCRM.Domain.Entities;

namespace SalesCRM.Application.Interfaces;

public sealed record AccessTokenResult(string AccessToken, DateTime ExpiresAtUtc, string Jti);

/// <summary>
/// Generates signed JWT access tokens for authenticated users.
/// </summary>
public interface IJwtTokenService
{
    AccessTokenResult GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles);
}
