using Microsoft.Extensions.DependencyInjection;
using SalesCRM.Application.Interfaces;
using SalesCRM.Application.Services;

namespace SalesCRM.Application;

/// <summary>
/// Dependency injection registration for the Application layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IResourceAuthorizationService, ResourceAuthorizationService>();
        return services;
    }
}
