namespace SalesCRM.API.Middleware;

/// <summary>
/// Applies defensive HTTP security response headers.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        var isSwaggerDev = environment.IsDevelopment() &&
            context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);

        if (!isSwaggerDev)
        {
            headers["Content-Security-Policy"] =
                "default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'self'";
        }

        await next(context);
    }
}
