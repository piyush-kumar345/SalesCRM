using SalesCRM.Domain.Constants;

namespace SalesCRM.API.Extensions;

/// <summary>
/// Registers reusable role-based authorization policies.
/// </summary>
public static class AuthorizationExtensions
{
    public static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(PolicyNames.RequireAuthenticatedUser, policy =>
                policy.RequireAuthenticatedUser())
            .AddPolicy(PolicyNames.SuperAdminOnly, policy =>
                policy.RequireRole(RoleNames.SuperAdmin))
            .AddPolicy(PolicyNames.ManagerOnly, policy =>
                policy.RequireRole(RoleNames.Manager))
            .AddPolicy(PolicyNames.AdminAccess, policy =>
                policy.RequireRole(RoleNames.SuperAdmin, RoleNames.Manager))
            .AddPolicy(PolicyNames.ManagerOrSuperAdmin, policy =>
                policy.RequireRole(RoleNames.SuperAdmin, RoleNames.Manager))
            .AddPolicy(PolicyNames.SalesAgentAccess, policy =>
                policy.RequireRole(RoleNames.SalesAgent));

        return services;
    }
}
