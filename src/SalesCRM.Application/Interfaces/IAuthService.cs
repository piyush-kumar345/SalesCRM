using SalesCRM.Application.DTOs.Auth;

namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Orchestrates authentication workflows: login, refresh rotation, logout revocation, and profile lookup.
/// </summary>
public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken cancellationToken = default);
    Task LogoutAsync(Guid userId, string? rawRefreshToken, string? ipAddress, CancellationToken cancellationToken = default);
    Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
