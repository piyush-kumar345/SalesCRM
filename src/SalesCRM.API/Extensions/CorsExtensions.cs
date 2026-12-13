namespace SalesCRM.API.Extensions;

/// <summary>
/// Configures restrictive CORS only when explicit allowed origins are configured.
/// </summary>
public static class CorsExtensions
{
    public const string PolicyName = "ConfiguredOriginsPolicy";

    public static IServiceCollection AddRestrictiveCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var validOrigins = allowedOrigins
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (environment.IsProduction())
        {
            foreach (var origin in validOrigins)
            {
                if (origin == "*" || !origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Production CORS origins must be explicit HTTPS origins without wildcards.");
                }
            }
        }

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                if (validOrigins.Length > 0)
                {
                    policy.WithOrigins(validOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                }
            });
        });

        return services;
    }
}
