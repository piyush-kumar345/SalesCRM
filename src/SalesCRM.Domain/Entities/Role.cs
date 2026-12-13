using SalesCRM.Domain.Common;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents a user role for database persistence (authentication is configured in a later phase).
/// </summary>
public class Role : AuditableEntity
{
    public required string Name { get; set; }
    public required string NormalizedName { get; set; }
    public string? Description { get; set; }

    public ICollection<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
}
