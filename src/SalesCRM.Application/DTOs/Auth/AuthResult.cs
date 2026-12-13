namespace SalesCRM.Application.DTOs.Auth;

/// <summary>
/// Internal service result carrying both the safe API payload and the refresh token for HttpOnly cookie transport.
/// </summary>
public sealed record AuthResult(
    AuthResponse Response,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);
