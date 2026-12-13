using Microsoft.OpenApi;

namespace SalesCRM.API.Extensions;

/// <summary>
/// Swagger/OpenAPI configuration extensions.
/// </summary>
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "SalesCRM API",
                Version = "v1",
                Description = "SalesCRM ASP.NET Core Web API (.NET 10) — Phase 1 Scaffolding"
            });
        });

        return services;
    }
}
