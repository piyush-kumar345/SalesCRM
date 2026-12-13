namespace SalesCRM.Application.Interfaces;

/// <summary>
/// Exposes authenticated user identity and role claims for application services and future resource checks.
/// </summary>
public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? Role { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string roleName);
}
