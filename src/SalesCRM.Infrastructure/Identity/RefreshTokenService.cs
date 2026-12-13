using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Entities;
using SalesCRM.Infrastructure.Identity.Options;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.Infrastructure.Identity;

/// <summary>
/// Manages cryptographic refresh tokens with SHA-256 storage, atomic rotation, and family revocation on reuse.
/// </summary>
public sealed class RefreshTokenService(
    AppDbContext dbContext,
    IOptions<JwtOptions> jwtOptions,
    IAuditLogService auditLogService) : IRefreshTokenService
{
    private readonly JwtOptions _options = jwtOptions.Value;

    public string GenerateRawToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string HashToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes);
    }

    public async Task<RefreshTokenIssueResult> CreateRefreshTokenAsync(
        Guid userId,
        Guid? tokenFamilyId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddDays(_options.RefreshTokenExpirationDays);
        var rawToken = GenerateRawToken();
        var tokenHash = HashToken(rawToken);
        var familyId = tokenFamilyId ?? Guid.NewGuid();

        var entity = new RefreshToken
        {
            UserId = userId,
            TokenFamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = expiresAt,
            CreatedByIp = ipAddress
        };

        dbContext.RefreshTokens.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new RefreshTokenIssueResult(rawToken, tokenHash, familyId, expiresAt);
    }

    public async Task<RefreshTokenRotationResult> RotateRefreshTokenAsync(
        string rawToken,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return new RefreshTokenRotationResult(false, false, null, null, null, "Refresh token is missing.");
        }

        var now = DateTime.UtcNow;
        var incomingHash = HashToken(rawToken);
        var newRawToken = GenerateRawToken();
        var newTokenHash = HashToken(newRawToken);
        var newExpiresAt = now.AddDays(_options.RefreshTokenExpirationDays);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Atomically claim and revoke the active token in SQL Server so concurrent replay cannot succeed.
        var rowsAffected = await dbContext.RefreshTokens
            .Where(t => t.TokenHash == incomingHash && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress)
                .SetProperty(t => t.RevokedReason, "Rotated")
                .SetProperty(t => t.ReplacedByTokenHash, newTokenHash),
                cancellationToken);

        if (rowsAffected == 1)
        {
            var claimedToken = await dbContext.RefreshTokens
                .AsNoTracking()
                .Where(t => t.TokenHash == incomingHash)
                .Select(t => new { t.UserId, t.TokenFamilyId })
                .SingleAsync(cancellationToken);

            var replacement = new RefreshToken
            {
                UserId = claimedToken.UserId,
                TokenFamilyId = claimedToken.TokenFamilyId,
                TokenHash = newTokenHash,
                CreatedAt = now,
                ExpiresAt = newExpiresAt,
                CreatedByIp = ipAddress
            };

            dbContext.RefreshTokens.Add(replacement);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new RefreshTokenRotationResult(
                true,
                false,
                claimedToken.UserId,
                newRawToken,
                newExpiresAt,
                null);
        }

        var existingToken = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(t => t.TokenHash == incomingHash)
            .Select(t => new { t.Id, t.UserId, t.TokenFamilyId, t.RevokedAt, t.ExpiresAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (existingToken is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return new RefreshTokenRotationResult(false, false, null, null, null, "Invalid refresh token.");
        }

        if (existingToken.RevokedAt.HasValue)
        {
            await dbContext.RefreshTokens
                .Where(t => t.TokenFamilyId == existingToken.TokenFamilyId && t.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedByIp, ipAddress)
                    .SetProperty(t => t.RevokedReason, "Refresh token reuse detected; token family revoked."),
                    cancellationToken);

            await auditLogService.LogAsync(
                existingToken.UserId,
                "RefreshTokenReuseDetected",
                nameof(RefreshToken),
                existingToken.Id.ToString(),
                null,
                $"{{\"tokenFamilyId\":\"{existingToken.TokenFamilyId}\"}}",
                ipAddress,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new RefreshTokenRotationResult(
                false,
                true,
                existingToken.UserId,
                null,
                null,
                "Refresh token reuse detected.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new RefreshTokenRotationResult(false, false, existingToken.UserId, null, null, "Refresh token expired.");
    }

    public async Task<bool> RevokeRefreshTokenAsync(
        string rawToken,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var tokenHash = HashToken(rawToken);

        var rowsAffected = await dbContext.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress)
                .SetProperty(t => t.RevokedReason, reason),
                cancellationToken);

        return rowsAffected > 0;
    }

    public async Task RevokeTokenFamilyAsync(
        Guid tokenFamilyId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        await dbContext.RefreshTokens
            .Where(t => t.TokenFamilyId == tokenFamilyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress)
                .SetProperty(t => t.RevokedReason, reason),
                cancellationToken);
    }
}
