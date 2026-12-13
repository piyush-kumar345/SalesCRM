namespace SalesCRM.Application.DTOs.Auth;

/// <summary>
/// Safe authenticated user profile returned by GET /api/v1/auth/me.
/// </summary>
public sealed class CurrentUserResponse
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
    public required bool IsActive { get; init; }
    public required IReadOnlyList<string> Roles { get; init; }
}
