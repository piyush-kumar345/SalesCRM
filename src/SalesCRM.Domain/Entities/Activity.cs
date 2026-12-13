using SalesCRM.Domain.Common;
using SalesCRM.Domain.Enums;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Activity timeline entry recorded against a lead.
/// </summary>
public class Activity : BaseEntity
{
    public Guid LeadId { get; set; }
    public Lead Lead { get; set; } = null!;

    public Guid PerformedByUserId { get; set; }
    public ApplicationUser PerformedByUser { get; set; } = null!;

    public ActivityType Type { get; set; } = ActivityType.Note;
    public required string Subject { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
