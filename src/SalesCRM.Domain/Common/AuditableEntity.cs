namespace SalesCRM.Domain.Common;

/// <summary>
/// Base entity tracking creation and last modification UTC timestamps.
/// </summary>
public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
