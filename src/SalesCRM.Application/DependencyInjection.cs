using Microsoft.Extensions.DependencyInjection;

namespace SalesCRM.Application;

/// <summary>
/// Dependency injection registration for the Application layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Application services and validators will be registered in subsequent phases.
        return services;
    }
}
