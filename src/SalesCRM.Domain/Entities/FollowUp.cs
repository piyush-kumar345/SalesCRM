using SalesCRM.Domain.Common;
using SalesCRM.Domain.Enums;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Scheduled follow-up action associated with a lead and an assigned agent.
/// </summary>
public class FollowUp : AuditableEntity
{
    public Guid LeadId { get; set; }
    public Lead Lead { get; set; } = null!;

    public Guid AssignedAgentId { get; set; }
    public ApplicationUser AssignedAgent { get; set; } = null!;

    public required string Title { get; set; }
    public string? Description { get; set; }
    public FollowUpType Type { get; set; } = FollowUpType.Call;
    public FollowUpStatus Status { get; set; } = FollowUpStatus.Pending;
    public DateTime ScheduledAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? OutcomeNotes { get; set; }
}
