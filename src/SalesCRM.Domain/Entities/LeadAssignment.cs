using SalesCRM.Domain.Common;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Historical record of lead assignment and reassignment events.
/// </summary>
public class LeadAssignment : BaseEntity
{
    public Guid LeadId { get; set; }
    public Lead Lead { get; set; } = null!;

    public Guid? PreviousAgentId { get; set; }
    public ApplicationUser? PreviousAgent { get; set; }

    public Guid AssignedToUserId { get; set; }
    public ApplicationUser AssignedToUser { get; set; } = null!;

    public Guid AssignedByUserId { get; set; }
    public ApplicationUser AssignedByUser { get; set; } = null!;

    public string? Reason { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
