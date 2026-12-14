namespace SalesCRM.Application.DTOs.Dashboard;

public sealed class SuperAdminDashboardDto
{
    public int TotalUsers { get; init; }
    public int ActiveUsers { get; init; }
    public int TotalManagers { get; init; }
    public int TotalSalesAgents { get; init; }
    public int UnassignedSalesAgents { get; init; }

    public int TotalLeads { get; init; }
    public int OpenLeads { get; init; }
    public int ConvertedLeads { get; init; }
    public int LostLeads { get; init; }
    public int TotalCustomers { get; init; }
    public int PendingFollowUps { get; init; }
    public int OverdueFollowUps { get; init; }

    public required SalesPerformanceDto SalesPerformance { get; init; }
    public required IReadOnlyList<LeadStatusCountDto> LeadStatusDistribution { get; init; }
    public required IReadOnlyList<MonthlyLeadTrendDto> MonthlyLeadTrends { get; init; }
    public required IReadOnlyList<RecentActivityDto> RecentActivities { get; init; }
    public required IReadOnlyList<TeamAgentPerformanceDto> AgentPerformanceOverview { get; init; }
}

public sealed class ManagerDashboardDto
{
    public int TeamSize { get; init; }
    public int ActiveSalesAgents { get; init; }

    public int TotalTeamLeads { get; init; }
    public int OpenLeads { get; init; }
    public int ConvertedLeads { get; init; }
    public int LostLeads { get; init; }
    public int TotalTeamCustomers { get; init; }
    public int PendingFollowUps { get; init; }
    public int OverdueFollowUps { get; init; }

    public required SalesPerformanceDto TeamPerformance { get; init; }
    public required IReadOnlyList<TeamAgentPerformanceDto> AgentLeaderboard { get; init; }
    public required IReadOnlyList<LeadStatusCountDto> LeadStatusDistribution { get; init; }
    public required IReadOnlyList<MonthlyLeadTrendDto> MonthlyTeamLeadTrends { get; init; }
    public required IReadOnlyList<UpcomingFollowUpDto> UpcomingTeamFollowUps { get; init; }
    public required IReadOnlyList<RecentActivityDto> RecentTeamActivities { get; init; }
}

public sealed class SalesAgentDashboardDto
{
    public int MyTotalLeads { get; init; }
    public int MyOpenLeads { get; init; }
    public int MyConvertedLeads { get; init; }
    public int MyLostLeads { get; init; }
    public int MyCustomers { get; init; }
    public int MyPendingFollowUps { get; init; }
    public int MyOverdueFollowUps { get; init; }

    public required SalesPerformanceDto MyPerformance { get; init; }
    public required IReadOnlyList<LeadStatusCountDto> MyLeadStatusDistribution { get; init; }
    public required IReadOnlyList<MonthlyLeadTrendDto> MyMonthlyLeadTrends { get; init; }
    public required IReadOnlyList<UpcomingFollowUpDto> MyUpcomingFollowUps { get; init; }
    public required IReadOnlyList<RecentActivityDto> RecentPersonalActivities { get; init; }
}

public sealed class DashboardOverviewResponse
{
    public required string Role { get; init; }
    public required string Range { get; init; }
    public required string RangeLabel { get; init; }
    public DateTime FilterFromUtc { get; init; }
    public DateTime FilterToUtc { get; init; }
    public DateTime GeneratedAtUtc { get; init; }

    public SuperAdminDashboardDto? SuperAdmin { get; init; }
    public ManagerDashboardDto? Manager { get; init; }
    public SalesAgentDashboardDto? SalesAgent { get; init; }
}
