using SalesCRM.Domain.Common;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents a customer account, optionally converted from a lead.
/// </summary>
public class Customer : AuditableEntity
{
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public string? CompanyName { get; set; }
    public string? Address { get; set; }

    public Guid? LeadId { get; set; }
    public Lead? OriginLead { get; set; }

    public Guid? AssignedAgentId { get; set; }
    public ApplicationUser? AssignedAgent { get; set; }
}
