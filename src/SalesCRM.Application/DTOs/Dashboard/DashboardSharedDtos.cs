namespace SalesCRM.Application.DTOs.Dashboard;

public sealed class SalesPerformanceDto
{
    public int OpenLeadCount { get; init; }
    public int ConvertedLeadCount { get; init; }
    public int LostLeadCount { get; init; }
    public decimal OpenEstimatedValue { get; init; }
    public decimal ConvertedEstimatedValue { get; init; }
    public decimal ConversionRatePercent { get; init; }
    public string MetricBasis { get; init; } = "Lead-based estimated sales metrics (not finalized deal revenue)";
}

public sealed class LeadStatusCountDto
{
    public required string Status { get; init; }
    public int Count { get; init; }
}

public sealed class MonthlyLeadTrendDto
{
    public int Year { get; init; }
    public int Month { get; init; }
    public required string Label { get; init; }
    public int LeadCount { get; init; }
    public int ConvertedCount { get; init; }
}

public sealed class RecentActivityDto
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public required string LeadName { get; init; }
    public required string Type { get; init; }
    public required string Subject { get; init; }
    public required string PerformedByName { get; init; }
    public DateTime OccurredAtUtc { get; init; }
}

public sealed class UpcomingFollowUpDto
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public required string LeadName { get; init; }
    public required string AssignedAgentName { get; init; }
    public required string Title { get; init; }
    public required string Type { get; init; }
    public required string Status { get; init; }
    public bool IsOverdue { get; init; }
    public DateTime ScheduledAtUtc { get; init; }
}

public sealed class TeamAgentPerformanceDto
{
    public Guid AgentId { get; init; }
    public required string AgentName { get; init; }
    public bool IsActive { get; init; }
    public int TotalLeads { get; init; }
    public int OpenLeads { get; init; }
    public int ConvertedLeads { get; init; }
    public int PendingFollowUps { get; init; }
    public int OverdueFollowUps { get; init; }
    public decimal ConvertedEstimatedValue { get; init; }
}
