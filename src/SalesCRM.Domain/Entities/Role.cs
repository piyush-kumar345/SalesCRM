using Microsoft.AspNetCore.Identity;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents an application role integrated with ASP.NET Core Identity.
/// </summary>
public class Role : IdentityRole<Guid>
{
    public Role()
    {
        Id = Guid.NewGuid();
    }

    public Role(string roleName) : base(roleName)
    {
        Id = Guid.NewGuid();
    }

    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
