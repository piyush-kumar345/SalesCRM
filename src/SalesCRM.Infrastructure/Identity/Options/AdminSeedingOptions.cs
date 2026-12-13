namespace SalesCRM.Infrastructure.Identity.Options;

/// <summary>
/// Configuration for initial SuperAdmin and Manager account seeding (supplied via User Secrets or env vars).
/// </summary>
public sealed class AdminSeedingOptions
{
    public const string SectionName = "AdminSeeding";

    public bool Enabled { get; set; }
    public AdminSeedAccountOptions? SuperAdmin { get; set; }
    public AdminSeedAccountOptions? Manager { get; set; }
}

public sealed class AdminSeedAccountOptions
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
}
