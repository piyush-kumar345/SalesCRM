using SalesCRM.Domain.Common;
using SalesCRM.Domain.Enums;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents a sales lead tracked in the CRM pipeline.
/// </summary>
public class Lead : AuditableEntity
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public LeadSource Source { get; set; } = LeadSource.Website;
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public decimal? EstimatedValue { get; set; }
    public string? Notes { get; set; }

    public Guid? AssignedAgentId { get; set; }
    public ApplicationUser? AssignedAgent { get; set; }

    public bool IsConverted { get; set; }
    public DateTime? ConvertedAt { get; set; }

    public Customer? ConvertedCustomer { get; set; }
    public ICollection<LeadAssignment> Assignments { get; set; } = new List<LeadAssignment>();
    public ICollection<FollowUp> FollowUps { get; set; } = new List<FollowUp>();
    public ICollection<Activity> Activities { get; set; } = new List<Activity>();
}
