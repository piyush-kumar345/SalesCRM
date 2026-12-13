using Microsoft.AspNetCore.Identity;
using SalesCRM.Application.DTOs.Auth;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Entities;
using SalesCRM.Domain.Exceptions;

namespace SalesCRM.Infrastructure.Identity;

/// <summary>
/// Implements login, refresh-token rotation, logout revocation, and safe profile retrieval.
/// </summary>
public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    IJwtTokenService jwtTokenService,
    IRefreshTokenService refreshTokenService,
    IAuditLogService auditLogService) : IAuthService
{
    public async Task<AuthResult> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(normalizedEmail);

        if (user is null)
        {
            await auditLogService.LogAsync(
                null,
                "LoginFailed",
                nameof(ApplicationUser),
                null,
                null,
                "{\"reason\":\"UnknownAccount\"}",
                ipAddress,
                cancellationToken);

            throw new AuthenticationFailedException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            await auditLogService.LogAsync(
                user.Id,
                "LoginRejectedInactive",
                nameof(ApplicationUser),
                user.Id.ToString(),
                null,
                null,
                ipAddress,
                cancellationToken);

            throw new AuthenticationFailedException("Invalid email or password.");
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            await auditLogService.LogAsync(
                user.Id,
                "LoginRejectedLockedOut",
                nameof(ApplicationUser),
                user.Id.ToString(),
                null,
                null,
                ipAddress,
                cancellationToken);

            throw new AuthenticationFailedException("Account is temporarily locked. Please try again later.");
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await userManager.AccessFailedAsync(user);
            var isNowLocked = await userManager.IsLockedOutAsync(user);

            await auditLogService.LogAsync(
                user.Id,
                isNowLocked ? "AccountLockedOut" : "LoginFailed",
                nameof(ApplicationUser),
                user.Id.ToString(),
                null,
                null,
                ipAddress,
                cancellationToken);

            if (isNowLocked)
            {
                throw new AuthenticationFailedException("Account is temporarily locked. Please try again later.");
            }

            throw new AuthenticationFailedException("Invalid email or password.");
        }

        if (user.AccessFailedCount > 0)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        var roles = await userManager.GetRolesAsync(user);
        var primaryRole = roles.FirstOrDefault()
            ?? throw new AuthenticationFailedException("User has no assigned role.");

        var accessToken = jwtTokenService.GenerateAccessToken(user, roles);
        var refreshToken = await refreshTokenService.CreateRefreshTokenAsync(
            user.Id,
            tokenFamilyId: null,
            ipAddress,
            cancellationToken);

        await auditLogService.LogAsync(
            user.Id,
            "LoginSucceeded",
            nameof(ApplicationUser),
            user.Id.ToString(),
            null,
            null,
            ipAddress,
            cancellationToken);

        var response = new AuthResponse
        {
            AccessToken = accessToken.AccessToken,
            ExpiresAtUtc = accessToken.ExpiresAtUtc,
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            DisplayName = user.FullName,
            Role = primaryRole
        };

        return new AuthResult(response, refreshToken.RawToken, refreshToken.ExpiresAtUtc);
    }

    public async Task<AuthResult> RefreshAsync(
        string rawRefreshToken,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var rotation = await refreshTokenService.RotateRefreshTokenAsync(
            rawRefreshToken,
            ipAddress,
            cancellationToken);

        if (!rotation.Succeeded || rotation.UserId is null || string.IsNullOrEmpty(rotation.NewRawToken) || !rotation.NewExpiresAtUtc.HasValue)
        {
            throw new AuthenticationFailedException("Invalid or expired refresh token.");
        }

        var user = await userManager.FindByIdAsync(rotation.UserId.Value.ToString());
        if (user is null || !user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            await refreshTokenService.RevokeRefreshTokenAsync(
                rotation.NewRawToken,
                "User unavailable during refresh",
                ipAddress,
                cancellationToken);

            throw new AuthenticationFailedException("Invalid or expired refresh token.");
        }

        var roles = await userManager.GetRolesAsync(user);
        var primaryRole = roles.FirstOrDefault()
            ?? throw new AuthenticationFailedException("User has no assigned role.");

        var accessToken = jwtTokenService.GenerateAccessToken(user, roles);

        await auditLogService.LogAsync(
            user.Id,
            "TokenRefreshed",
            nameof(ApplicationUser),
            user.Id.ToString(),
            null,
            null,
            ipAddress,
            cancellationToken);

        var response = new AuthResponse
        {
            AccessToken = accessToken.AccessToken,
            ExpiresAtUtc = accessToken.ExpiresAtUtc,
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            DisplayName = user.FullName,
            Role = primaryRole
        };

        return new AuthResult(response, rotation.NewRawToken, rotation.NewExpiresAtUtc.Value);
    }

    public async Task LogoutAsync(
        Guid userId,
        string? rawRefreshToken,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            await refreshTokenService.RevokeRefreshTokenAsync(
                rawRefreshToken,
                "User logout",
                ipAddress,
                cancellationToken);
        }

        await auditLogService.LogAsync(
            userId,
            "Logout",
            nameof(ApplicationUser),
            userId.ToString(),
            null,
            null,
            ipAddress,
            cancellationToken);
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            throw new AuthenticationFailedException("User account is unavailable.");
        }

        var roles = await userManager.GetRolesAsync(user);

        return new CurrentUserResponse
        {
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            DisplayName = user.FullName,
            IsActive = user.IsActive,
            Roles = roles.ToList().AsReadOnly()
        };
    }
}
