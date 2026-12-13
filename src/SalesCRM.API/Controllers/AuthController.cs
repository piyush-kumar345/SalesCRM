using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SalesCRM.API.Extensions;
using SalesCRM.Application.DTOs.Auth;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;

namespace SalesCRM.API.Controllers;

/// <summary>
/// Authentication endpoints: login, refresh-token rotation, logout revocation, and profile lookup.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService authService,
    ICurrentUserService currentUserService,
    IWebHostEnvironment environment) : ControllerBase
{
    public const string RefreshCookieName = "salescrm_refresh_token";

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.LoginPolicy)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, GetClientIp(), cancellationToken);
        SetRefreshTokenCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RefreshPolicy)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        var rawToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            ClearRefreshTokenCookie();
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Authentication Failed",
                Detail = "Invalid or expired refresh token."
            });
        }

        try
        {
            var result = await authService.RefreshAsync(rawToken, GetClientIp(), cancellationToken);
            SetRefreshTokenCookie(result.RefreshToken, result.RefreshTokenExpiresAtUtc);
            return Ok(result.Response);
        }
        catch
        {
            ClearRefreshTokenCookie();
            throw;
        }
    }

    [HttpPost("logout")]
    [Authorize(Policy = PolicyNames.RequireAuthenticatedUser)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return Unauthorized();
        }

        var rawToken = Request.Cookies[RefreshCookieName];
        await authService.LogoutAsync(currentUserService.UserId.Value, rawToken, GetClientIp(), cancellationToken);
        ClearRefreshTokenCookie();

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Policy = PolicyNames.RequireAuthenticatedUser)]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return Unauthorized();
        }

        var profile = await authService.GetCurrentUserAsync(currentUserService.UserId.Value, cancellationToken);
        return Ok(profile);
    }

    private void SetRefreshTokenCookie(string refreshToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, refreshToken, BuildRefreshCookieOptions(expiresAtUtc));
    }

    private void ClearRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshCookieName, BuildRefreshCookieOptions(null));
    }

    private CookieOptions BuildRefreshCookieOptions(DateTime? expiresAtUtc)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !environment.IsDevelopment() || Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth",
            Expires = expiresAtUtc
        };
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}
