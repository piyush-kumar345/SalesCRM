using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace SalesCRM.API.Extensions;

public sealed class AuthRateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1000)]
    public int LoginPermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int LoginWindowSeconds { get; set; } = 60;

    [Range(1, 1000)]
    public int RefreshPermitLimit { get; set; } = 20;

    [Range(1, 3600)]
    public int RefreshWindowSeconds { get; set; } = 60;

    [Range(1, 5000)]
    public int DashboardPermitLimit { get; set; } = 60;

    [Range(1, 3600)]
    public int DashboardWindowSeconds { get; set; } = 60;
}

/// <summary>
/// Configures fixed-window rate limiting on authentication and dashboard endpoints partitioned strictly by connection remote IP.
/// </summary>
public static class RateLimitingExtensions
{
    public const string LoginPolicy = "auth-login";
    public const string RefreshPolicy = "auth-refresh";
    public const string DashboardPolicy = "dashboard-read";

    public static IServiceCollection AddAuthRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<AuthRateLimitingOptions>()
            .Bind(configuration.GetSection(AuthRateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(limiterOptions =>
        {
            limiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiterOptions.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Too many authentication requests. Please try again later."
                };

                await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            };

            limiterOptions.AddPolicy(LoginPolicy, httpContext =>
            {
                var settings = httpContext.RequestServices
                    .GetRequiredService<IOptions<AuthRateLimitingOptions>>().Value;

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.LoginPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.LoginWindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            limiterOptions.AddPolicy(RefreshPolicy, httpContext =>
            {
                var settings = httpContext.RequestServices
                    .GetRequiredService<IOptions<AuthRateLimitingOptions>>().Value;

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.RefreshPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.RefreshWindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            limiterOptions.AddPolicy(DashboardPolicy, httpContext =>
            {
                var settings = httpContext.RequestServices
                    .GetRequiredService<IOptions<AuthRateLimitingOptions>>().Value;

                var userKey = httpContext.User?.FindFirst("sub")?.Value;
                var partitionKey = !string.IsNullOrWhiteSpace(userKey)
                    ? $"user:{userKey}"
                    : GetPartitionKey(httpContext);

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: partitionKey,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.DashboardPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.DashboardWindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }

    // Partition strictly by TCP connection remote IP so clients cannot bypass limits by spoofing headers.
    private static string GetPartitionKey(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown-remote-ip";
}
