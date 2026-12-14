namespace SalesCRM.Domain.Constants;

/// <summary>
/// Authorization policy name constants used across controllers and policy registration.
/// </summary>
public static class PolicyNames
{
    public const string RequireAuthenticatedUser = "RequireAuthenticatedUser";
    public const string SuperAdminOnly = "SuperAdminOnly";
    public const string ManagerOnly = "ManagerOnly";
    public const string AdminAccess = "AdminAccess";
    public const string ManagerOrSuperAdmin = "ManagerOrSuperAdmin";
    public const string SalesAgentAccess = "SalesAgentAccess";
}
