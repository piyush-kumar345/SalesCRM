using Microsoft.Extensions.DependencyInjection;

namespace SalesCRM.Infrastructure;

/// <summary>
/// Dependency injection registration for the Infrastructure layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Persistence, Identity, and infrastructure services will be registered in subsequent phases.
        return services;
    }
}
