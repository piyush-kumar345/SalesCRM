using Microsoft.AspNetCore.Identity;

namespace SalesCRM.Domain.Entities;

/// <summary>
/// Represents a system user (SuperAdmin, Manager, or SalesAgent) integrated with ASP.NET Core Identity.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.NewGuid();
    }

    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Optional manager reference for SalesAgent accounts (must reference an ApplicationUser in the Manager role).
    /// </summary>
    public Guid? ManagerId { get; set; }
    public ApplicationUser? Manager { get; set; }
    public ICollection<ApplicationUser> ManagedAgents { get; set; } = new List<ApplicationUser>();

    public ICollection<Lead> AssignedLeads { get; set; } = new List<Lead>();
    public ICollection<Customer> AssignedCustomers { get; set; } = new List<Customer>();
    public ICollection<FollowUp> AssignedFollowUps { get; set; } = new List<FollowUp>();
    public ICollection<Activity> PerformedActivities { get; set; } = new List<Activity>();
    public ICollection<LeadAssignment> AssignmentsReceived { get; set; } = new List<LeadAssignment>();
    public ICollection<LeadAssignment> AssignmentsMade { get; set; } = new List<LeadAssignment>();
    public ICollection<LeadAssignment> PreviousAssignments { get; set; } = new List<LeadAssignment>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
