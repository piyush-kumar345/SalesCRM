namespace SalesCRM.Application.DTOs.Auth;

/// <summary>
/// Safe authentication response returned on login and token refresh.
/// </summary>
public sealed class AuthResponse
{
    public required string AccessToken { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
    public required string Role { get; init; }
}
