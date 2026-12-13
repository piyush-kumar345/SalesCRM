namespace SalesCRM.Domain.Common;

/// <summary>
/// Base entity with a GUID primary key.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
}
