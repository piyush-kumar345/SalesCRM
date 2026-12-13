using SalesCRM.Domain.Common;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents a system user (SuperAdmin, Manager, or SalesAgent) for persistence foundation.
/// </summary>
public class ApplicationUser : AuditableEntity
{
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; } = true;

    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;

    public ICollection<Lead> AssignedLeads { get; set; } = new List<Lead>();
    public ICollection<Customer> AssignedCustomers { get; set; } = new List<Customer>();
    public ICollection<FollowUp> AssignedFollowUps { get; set; } = new List<FollowUp>();
    public ICollection<Activity> PerformedActivities { get; set; } = new List<Activity>();
    public ICollection<LeadAssignment> AssignmentsReceived { get; set; } = new List<LeadAssignment>();
    public ICollection<LeadAssignment> AssignmentsMade { get; set; } = new List<LeadAssignment>();
    public ICollection<LeadAssignment> PreviousAssignments { get; set; } = new List<LeadAssignment>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
