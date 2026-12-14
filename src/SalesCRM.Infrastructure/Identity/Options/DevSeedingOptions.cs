namespace SalesCRM.Infrastructure.Identity.Options;

/// <summary>
/// Development-only configuration for seeding a temporary SalesAgent test account via User Secrets.
/// </summary>
public sealed class DevSeedingOptions
{
    public const string SectionName = "DevSeeding";

    public DevSalesAgentSeedOptions? SalesAgent { get; set; }
}

public sealed class DevSalesAgentSeedOptions
{
    public bool Enabled { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ManagerEmail { get; set; }
}
