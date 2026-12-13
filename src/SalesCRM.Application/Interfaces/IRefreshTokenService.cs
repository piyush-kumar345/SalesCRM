namespace SalesCRM.Application.Interfaces;

public sealed record RefreshTokenIssueResult(
    string RawToken,
    string TokenHash,
    Guid TokenFamilyId,
    DateTime ExpiresAtUtc);

public sealed record RefreshTokenRotationResult(
    bool Succeeded,
    bool ReuseDetected,
    Guid? UserId,
    string? NewRawToken,
    DateTime? NewExpiresAtUtc,
    string? FailureReason);

/// <summary>
/// Manages cryptographically random refresh tokens, SHA-256 hashing, atomic rotation, and reuse revocation.
/// </summary>
public interface IRefreshTokenService
{
    string GenerateRawToken();
    string HashToken(string rawToken);

    Task<RefreshTokenIssueResult> CreateRefreshTokenAsync(
        Guid userId,
        Guid? tokenFamilyId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<RefreshTokenRotationResult> RotateRefreshTokenAsync(
        string rawToken,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeRefreshTokenAsync(
        string rawToken,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task RevokeTokenFamilyAsync(
        Guid tokenFamilyId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
