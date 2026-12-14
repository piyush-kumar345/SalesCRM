using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SalesCRM.Application.DTOs.Dashboard;
using SalesCRM.Application.Interfaces;
using SalesCRM.Domain.Constants;
using SalesCRM.Domain.Entities;
using SalesCRM.Domain.Enums;
using SalesCRM.Domain.Exceptions;
using SalesCRM.Infrastructure.Persistence;

namespace SalesCRM.Infrastructure.Services;

/// <summary>
/// Executes read-only, role-scoped SQL Server queries for SuperAdmin, Manager, and SalesAgent dashboards.
/// </summary>
public sealed class DashboardService(
    AppDbContext dbContext,
    ICurrentUserService currentUserService) : IDashboardService
{
    private static readonly LeadStatus[] OrderedLeadStatuses =
    [
        LeadStatus.New,
        LeadStatus.Contacted,
        LeadStatus.Qualified,
        LeadStatus.Proposal,
        LeadStatus.Negotiation,
        LeadStatus.Converted,
        LeadStatus.Lost
    ];

    public async Task<DashboardOverviewResponse> GetOverviewForCurrentUserAsync(
        DashboardDateRange range,
        CancellationToken cancellationToken = default)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            throw new AuthenticationFailedException("Authentication is required.");
        }

        if (currentUserService.IsInRole(RoleNames.SuperAdmin))
        {
            return await GetSuperAdminOverviewAsync(range, cancellationToken);
        }

        if (currentUserService.IsInRole(RoleNames.Manager))
        {
            return await GetManagerOverviewAsync(currentUserService.UserId.Value, range, cancellationToken);
        }

        if (currentUserService.IsInRole(RoleNames.SalesAgent))
        {
            return await GetSalesAgentOverviewAsync(currentUserService.UserId.Value, range, cancellationToken);
        }

        throw new ForbiddenAccessException("Your account does not hold a recognized CRM role.");
    }

    public async Task<DashboardOverviewResponse> GetSuperAdminOverviewAsync(
        DashboardDateRange range,
        CancellationToken cancellationToken = default)
    {
        var window = DashboardDateRangeHelper.ResolveWindow(range);
        var utcNow = window.ToUtc;

        // 1. User & Role snapshot counts (avoid join duplication by counting Users directly + role counts).
        var userSnapshot = await dbContext.Users
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalUsers = g.Count(),
                ActiveUsers = g.Count(u => u.IsActive)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var roleCounts = await (
            from ur in dbContext.UserRoles.AsNoTracking()
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            join u in dbContext.Users.AsNoTracking() on ur.UserId equals u.Id
            group u by r.Name into g
            select new
            {
                RoleName = g.Key,
                Count = g.Count(),
                UnassignedCount = g.Count(x => x.ManagerId == null)
            })
            .ToListAsync(cancellationToken);

        var totalManagers = roleCounts.FirstOrDefault(r => r.RoleName == RoleNames.Manager)?.Count ?? 0;
        var salesAgentRoleRow = roleCounts.FirstOrDefault(r => r.RoleName == RoleNames.SalesAgent);
        var totalSalesAgents = salesAgentRoleRow?.Count ?? 0;
        var unassignedSalesAgents = salesAgentRoleRow?.UnassignedCount ?? 0;

        // 2. Date-scoped leads across entire organization.
        var leadsInRange = dbContext.Leads
            .AsNoTracking()
            .Where(l => l.CreatedAt >= window.FromUtc && l.CreatedAt <= window.ToUtc);

        var leadMetrics = await ComputeLeadMetricsAsync(leadsInRange, cancellationToken);
        var monthlyTrends = await ComputeMonthlyLeadTrendsAsync(leadsInRange, window, cancellationToken);

        // 3. System-wide customers and follow-ups.
        var totalCustomers = await dbContext.Customers.AsNoTracking().CountAsync(cancellationToken);
        var followUpCounts = await ComputeFollowUpCountsAsync(dbContext.FollowUps.AsNoTracking(), utcNow, cancellationToken);

        // 4. Recent activities in selected date range.
        var activitiesInRange = dbContext.Activities
            .AsNoTracking()
            .Where(a => a.OccurredAt >= window.FromUtc && a.OccurredAt <= window.ToUtc);
        var recentActivities = await GetRecentActivitiesAsync(activitiesInRange, cancellationToken);

        // 5. System-wide SalesAgent performance overview.
        var allAgents = await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where r.Name == RoleNames.SalesAgent
            orderby u.FullName
            select new AgentSummaryRow(u.Id, u.FullName, u.IsActive))
            .ToListAsync(cancellationToken);

        var agentPerformance = await ComputeAgentPerformanceAsync(
            allAgents,
            leadsInRange,
            dbContext.FollowUps.AsNoTracking(),
            utcNow,
            cancellationToken);

        return new DashboardOverviewResponse
        {
            Role = RoleNames.SuperAdmin,
            Range = window.Key,
            RangeLabel = window.Label,
            FilterFromUtc = window.FromUtc,
            FilterToUtc = window.ToUtc,
            GeneratedAtUtc = utcNow,
            SuperAdmin = new SuperAdminDashboardDto
            {
                TotalUsers = userSnapshot?.TotalUsers ?? 0,
                ActiveUsers = userSnapshot?.ActiveUsers ?? 0,
                TotalManagers = totalManagers,
                TotalSalesAgents = totalSalesAgents,
                UnassignedSalesAgents = unassignedSalesAgents,
                TotalLeads = leadMetrics.TotalLeads,
                OpenLeads = leadMetrics.OpenLeads,
                ConvertedLeads = leadMetrics.ConvertedLeads,
                LostLeads = leadMetrics.LostLeads,
                TotalCustomers = totalCustomers,
                PendingFollowUps = followUpCounts.PendingUpcoming,
                OverdueFollowUps = followUpCounts.Overdue,
                SalesPerformance = leadMetrics.Performance,
                LeadStatusDistribution = leadMetrics.Distribution,
                MonthlyLeadTrends = monthlyTrends,
                RecentActivities = recentActivities,
                AgentPerformanceOverview = agentPerformance
            }
        };
    }

    public async Task<DashboardOverviewResponse> GetManagerOverviewAsync(
        Guid managerUserId,
        DashboardDateRange range,
        CancellationToken cancellationToken = default)
    {
        var window = DashboardDateRangeHelper.ResolveWindow(range);
        var utcNow = window.ToUtc;

        // Strictly load ONLY SalesAgents currently assigned to this Manager via ApplicationUser.ManagerId.
        var teamAgents = await (
            from u in dbContext.Users.AsNoTracking()
            join ur in dbContext.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.ManagerId == managerUserId && r.Name == RoleNames.SalesAgent
            orderby u.FullName
            select new AgentSummaryRow(u.Id, u.FullName, u.IsActive))
            .ToListAsync(cancellationToken);

        var teamAgentIds = teamAgents.Select(a => a.Id).ToList();

        if (teamAgentIds.Count == 0)
        {
            return new DashboardOverviewResponse
            {
                Role = RoleNames.Manager,
                Range = window.Key,
                RangeLabel = window.Label,
                FilterFromUtc = window.FromUtc,
                FilterToUtc = window.ToUtc,
                GeneratedAtUtc = utcNow,
                Manager = new ManagerDashboardDto
                {
                    TeamSize = 0,
                    ActiveSalesAgents = 0,
                    TotalTeamLeads = 0,
                    OpenLeads = 0,
                    ConvertedLeads = 0,
                    LostLeads = 0,
                    TotalTeamCustomers = 0,
                    PendingFollowUps = 0,
                    OverdueFollowUps = 0,
                    TeamPerformance = CreateEmptyPerformance(),
                    AgentLeaderboard = [],
                    LeadStatusDistribution = CreateZeroStatusDistribution(),
                    MonthlyTeamLeadTrends = BuildEmptyMonthlyTrends(window),
                    UpcomingTeamFollowUps = [],
                    RecentTeamActivities = []
                }
            };
        }

        var teamLeadsInRange = dbContext.Leads
            .AsNoTracking()
            .Where(l => l.AssignedAgentId.HasValue &&
                        teamAgentIds.Contains(l.AssignedAgentId.Value) &&
                        l.CreatedAt >= window.FromUtc &&
                        l.CreatedAt <= window.ToUtc);

        var leadMetrics = await ComputeLeadMetricsAsync(teamLeadsInRange, cancellationToken);
        var monthlyTrends = await ComputeMonthlyLeadTrendsAsync(teamLeadsInRange, window, cancellationToken);

        var totalTeamCustomers = await dbContext.Customers
            .AsNoTracking()
            .CountAsync(c => c.AssignedAgentId.HasValue && teamAgentIds.Contains(c.AssignedAgentId.Value), cancellationToken);

        var teamFollowUps = dbContext.FollowUps
            .AsNoTracking()
            .Where(f => teamAgentIds.Contains(f.AssignedAgentId));

        var followUpCounts = await ComputeFollowUpCountsAsync(teamFollowUps, utcNow, cancellationToken);
        var upcomingFollowUps = await GetUpcomingFollowUpsAsync(teamFollowUps, utcNow, cancellationToken);

        var teamActivitiesInRange = dbContext.Activities
            .AsNoTracking()
            .Where(a => a.Lead.AssignedAgentId.HasValue &&
                        teamAgentIds.Contains(a.Lead.AssignedAgentId.Value) &&
                        a.OccurredAt >= window.FromUtc &&
                        a.OccurredAt <= window.ToUtc);

        var recentActivities = await GetRecentActivitiesAsync(teamActivitiesInRange, cancellationToken);

        var leaderboard = await ComputeAgentPerformanceAsync(
            teamAgents,
            teamLeadsInRange,
            teamFollowUps,
            utcNow,
            cancellationToken);

        return new DashboardOverviewResponse
        {
            Role = RoleNames.Manager,
            Range = window.Key,
            RangeLabel = window.Label,
            FilterFromUtc = window.FromUtc,
            FilterToUtc = window.ToUtc,
            GeneratedAtUtc = utcNow,
            Manager = new ManagerDashboardDto
            {
                TeamSize = teamAgents.Count,
                ActiveSalesAgents = teamAgents.Count(a => a.IsActive),
                TotalTeamLeads = leadMetrics.TotalLeads,
                OpenLeads = leadMetrics.OpenLeads,
                ConvertedLeads = leadMetrics.ConvertedLeads,
                LostLeads = leadMetrics.LostLeads,
                TotalTeamCustomers = totalTeamCustomers,
                PendingFollowUps = followUpCounts.PendingUpcoming,
                OverdueFollowUps = followUpCounts.Overdue,
                TeamPerformance = leadMetrics.Performance,
                AgentLeaderboard = leaderboard,
                LeadStatusDistribution = leadMetrics.Distribution,
                MonthlyTeamLeadTrends = monthlyTrends,
                UpcomingTeamFollowUps = upcomingFollowUps,
                RecentTeamActivities = recentActivities
            }
        };
    }

    public async Task<DashboardOverviewResponse> GetSalesAgentOverviewAsync(
        Guid agentUserId,
        DashboardDateRange range,
        CancellationToken cancellationToken = default)
    {
        var window = DashboardDateRangeHelper.ResolveWindow(range);
        var utcNow = window.ToUtc;

        var myLeadsInRange = dbContext.Leads
            .AsNoTracking()
            .Where(l => l.AssignedAgentId == agentUserId &&
                        l.CreatedAt >= window.FromUtc &&
                        l.CreatedAt <= window.ToUtc);

        var leadMetrics = await ComputeLeadMetricsAsync(myLeadsInRange, cancellationToken);
        var monthlyTrends = await ComputeMonthlyLeadTrendsAsync(myLeadsInRange, window, cancellationToken);

        var myCustomers = await dbContext.Customers
            .AsNoTracking()
            .CountAsync(c => c.AssignedAgentId == agentUserId, cancellationToken);

        var myFollowUps = dbContext.FollowUps
            .AsNoTracking()
            .Where(f => f.AssignedAgentId == agentUserId);

        var followUpCounts = await ComputeFollowUpCountsAsync(myFollowUps, utcNow, cancellationToken);
        var upcomingFollowUps = await GetUpcomingFollowUpsAsync(myFollowUps, utcNow, cancellationToken);

        // Strictly scope activities to leads currently assigned to this SalesAgent.
        var myActivitiesInRange = dbContext.Activities
            .AsNoTracking()
            .Where(a => a.Lead.AssignedAgentId == agentUserId &&
                        a.OccurredAt >= window.FromUtc &&
                        a.OccurredAt <= window.ToUtc);

        var recentActivities = await GetRecentActivitiesAsync(myActivitiesInRange, cancellationToken);

        return new DashboardOverviewResponse
        {
            Role = RoleNames.SalesAgent,
            Range = window.Key,
            RangeLabel = window.Label,
            FilterFromUtc = window.FromUtc,
            FilterToUtc = window.ToUtc,
            GeneratedAtUtc = utcNow,
            SalesAgent = new SalesAgentDashboardDto
            {
                MyTotalLeads = leadMetrics.TotalLeads,
                MyOpenLeads = leadMetrics.OpenLeads,
                MyConvertedLeads = leadMetrics.ConvertedLeads,
                MyLostLeads = leadMetrics.LostLeads,
                MyCustomers = myCustomers,
                MyPendingFollowUps = followUpCounts.PendingUpcoming,
                MyOverdueFollowUps = followUpCounts.Overdue,
                MyPerformance = leadMetrics.Performance,
                MyLeadStatusDistribution = leadMetrics.Distribution,
                MyMonthlyLeadTrends = monthlyTrends,
                MyUpcomingFollowUps = upcomingFollowUps,
                RecentPersonalActivities = recentActivities
            }
        };
    }

    private static async Task<LeadMetricSummary> ComputeLeadMetricsAsync(
        IQueryable<Lead> scopedLeads,
        CancellationToken cancellationToken)
    {
        var grouped = await scopedLeads
            .GroupBy(l => l.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count(),
                EstimatedValue = g.Sum(l => l.EstimatedValue ?? 0m)
            })
            .ToListAsync(cancellationToken);

        var countsByStatus = grouped.ToDictionary(x => x.Status, x => x.Count);
        var valuesByStatus = grouped.ToDictionary(x => x.Status, x => x.EstimatedValue);

        var distribution = OrderedLeadStatuses
            .Select(status => new LeadStatusCountDto
            {
                Status = status.ToString(),
                Count = countsByStatus.GetValueOrDefault(status, 0)
            })
            .ToList();

        var convertedCount = countsByStatus.GetValueOrDefault(LeadStatus.Converted, 0);
        var lostCount = countsByStatus.GetValueOrDefault(LeadStatus.Lost, 0);
        var totalLeads = grouped.Sum(x => x.Count);
        var openCount = totalLeads - convertedCount - lostCount;

        var convertedValue = valuesByStatus.GetValueOrDefault(LeadStatus.Converted, 0m);
        var openValue = grouped
            .Where(x => x.Status != LeadStatus.Converted && x.Status != LeadStatus.Lost)
            .Sum(x => x.EstimatedValue);

        var conversionRate = totalLeads == 0
            ? 0m
            : Math.Round((decimal)convertedCount * 100m / totalLeads, 2, MidpointRounding.AwayFromZero);

        var performance = new SalesPerformanceDto
        {
            OpenLeadCount = openCount,
            ConvertedLeadCount = convertedCount,
            LostLeadCount = lostCount,
            OpenEstimatedValue = openValue,
            ConvertedEstimatedValue = convertedValue,
            ConversionRatePercent = conversionRate
        };

        return new LeadMetricSummary(totalLeads, openCount, convertedCount, lostCount, performance, distribution);
    }

    private static async Task<IReadOnlyList<MonthlyLeadTrendDto>> ComputeMonthlyLeadTrendsAsync(
        IQueryable<Lead> scopedLeads,
        DashboardDateWindow window,
        CancellationToken cancellationToken)
    {
        var monthlyRaw = await scopedLeads
            .GroupBy(l => new { l.CreatedAt.Year, l.CreatedAt.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                LeadCount = g.Count(),
                ConvertedCount = g.Count(l => l.Status == LeadStatus.Converted)
            })
            .ToListAsync(cancellationToken);

        var lookup = monthlyRaw.ToDictionary(
            x => (x.Year, x.Month),
            x => (x.LeadCount, x.ConvertedCount));

        var buckets = new List<MonthlyLeadTrendDto>();
        var cursor = new DateTime(window.FromUtc.Year, window.FromUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var endMonth = new DateTime(window.ToUtc.Year, window.ToUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        while (cursor <= endMonth)
        {
            var found = lookup.TryGetValue((cursor.Year, cursor.Month), out var counts);
            buckets.Add(new MonthlyLeadTrendDto
            {
                Year = cursor.Year,
                Month = cursor.Month,
                Label = cursor.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                LeadCount = found ? counts.LeadCount : 0,
                ConvertedCount = found ? counts.ConvertedCount : 0
            });
            cursor = cursor.AddMonths(1);
        }

        return buckets;
    }

    private static async Task<(int PendingUpcoming, int Overdue)> ComputeFollowUpCountsAsync(
        IQueryable<FollowUp> scopedFollowUps,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        // Mutually exclusive aggregation: each FollowUp row is counted in at most one bucket.
        var summary = await scopedFollowUps
            .GroupBy(_ => 1)
            .Select(g => new
            {
                PendingUpcoming = g.Count(f =>
                    f.Status == FollowUpStatus.Pending && f.ScheduledAt >= utcNow),
                Overdue = g.Count(f =>
                    f.Status == FollowUpStatus.Overdue ||
                    (f.Status == FollowUpStatus.Pending && f.ScheduledAt < utcNow))
            })
            .FirstOrDefaultAsync(cancellationToken);

        return summary is null ? (0, 0) : (summary.PendingUpcoming, summary.Overdue);
    }

    private static async Task<IReadOnlyList<UpcomingFollowUpDto>> GetUpcomingFollowUpsAsync(
        IQueryable<FollowUp> scopedFollowUps,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        return await scopedFollowUps
            .Where(f => f.Status == FollowUpStatus.Pending || f.Status == FollowUpStatus.Overdue)
            .OrderBy(f => f.ScheduledAt)
            .Take(10)
            .Select(f => new UpcomingFollowUpDto
            {
                Id = f.Id,
                LeadId = f.LeadId,
                LeadName = (f.Lead.FirstName + " " + f.Lead.LastName).Trim(),
                AssignedAgentName = f.AssignedAgent.FullName,
                Title = f.Title,
                Type = f.Type.ToString(),
                Status = f.Status.ToString(),
                IsOverdue = f.Status == FollowUpStatus.Overdue ||
                            (f.Status == FollowUpStatus.Pending && f.ScheduledAt < utcNow),
                ScheduledAtUtc = f.ScheduledAt
            })
            .ToListAsync(cancellationToken);
    }

    private static async Task<IReadOnlyList<RecentActivityDto>> GetRecentActivitiesAsync(
        IQueryable<Activity> scopedActivities,
        CancellationToken cancellationToken)
    {
        return await scopedActivities
            .OrderByDescending(a => a.OccurredAt)
            .Take(10)
            .Select(a => new RecentActivityDto
            {
                Id = a.Id,
                LeadId = a.LeadId,
                LeadName = (a.Lead.FirstName + " " + a.Lead.LastName).Trim(),
                Type = a.Type.ToString(),
                Subject = a.Subject,
                PerformedByName = a.PerformedByUser.FullName,
                OccurredAtUtc = a.OccurredAt
            })
            .ToListAsync(cancellationToken);
    }

    private static async Task<IReadOnlyList<TeamAgentPerformanceDto>> ComputeAgentPerformanceAsync(
        IReadOnlyList<AgentSummaryRow> agents,
        IQueryable<Lead> scopedLeads,
        IQueryable<FollowUp> scopedFollowUps,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        if (agents.Count == 0)
        {
            return [];
        }

        var agentIds = agents.Select(a => a.Id).ToList();

        var leadStats = await scopedLeads
            .Where(l => l.AssignedAgentId.HasValue && agentIds.Contains(l.AssignedAgentId.Value))
            .GroupBy(l => l.AssignedAgentId!.Value)
            .Select(g => new
            {
                AgentId = g.Key,
                TotalLeads = g.Count(),
                OpenLeads = g.Count(l => l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost),
                ConvertedLeads = g.Count(l => l.Status == LeadStatus.Converted),
                ConvertedEstimatedValue = g.Sum(l => l.Status == LeadStatus.Converted ? (l.EstimatedValue ?? 0m) : 0m)
            })
            .ToListAsync(cancellationToken);

        var followUpStats = await scopedFollowUps
            .Where(f => agentIds.Contains(f.AssignedAgentId))
            .GroupBy(f => f.AssignedAgentId)
            .Select(g => new
            {
                AgentId = g.Key,
                PendingFollowUps = g.Count(f => f.Status == FollowUpStatus.Pending && f.ScheduledAt >= utcNow),
                OverdueFollowUps = g.Count(f =>
                    f.Status == FollowUpStatus.Overdue ||
                    (f.Status == FollowUpStatus.Pending && f.ScheduledAt < utcNow))
            })
            .ToListAsync(cancellationToken);

        var leadMap = leadStats.ToDictionary(x => x.AgentId);
        var followUpMap = followUpStats.ToDictionary(x => x.AgentId);

        return agents
            .Select(agent =>
            {
                leadMap.TryGetValue(agent.Id, out var ls);
                followUpMap.TryGetValue(agent.Id, out var fs);

                return new TeamAgentPerformanceDto
                {
                    AgentId = agent.Id,
                    AgentName = agent.FullName,
                    IsActive = agent.IsActive,
                    TotalLeads = ls?.TotalLeads ?? 0,
                    OpenLeads = ls?.OpenLeads ?? 0,
                    ConvertedLeads = ls?.ConvertedLeads ?? 0,
                    PendingFollowUps = fs?.PendingFollowUps ?? 0,
                    OverdueFollowUps = fs?.OverdueFollowUps ?? 0,
                    ConvertedEstimatedValue = ls?.ConvertedEstimatedValue ?? 0m
                };
            })
            .OrderByDescending(x => x.ConvertedEstimatedValue)
            .ThenByDescending(x => x.ConvertedLeads)
            .ThenByDescending(x => x.TotalLeads)
            .ThenBy(x => x.AgentName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static SalesPerformanceDto CreateEmptyPerformance() => new()
    {
        OpenLeadCount = 0,
        ConvertedLeadCount = 0,
        LostLeadCount = 0,
        OpenEstimatedValue = 0m,
        ConvertedEstimatedValue = 0m,
        ConversionRatePercent = 0m
    };

    private static IReadOnlyList<LeadStatusCountDto> CreateZeroStatusDistribution() =>
        OrderedLeadStatuses
            .Select(s => new LeadStatusCountDto { Status = s.ToString(), Count = 0 })
            .ToList();

    private static IReadOnlyList<MonthlyLeadTrendDto> BuildEmptyMonthlyTrends(DashboardDateWindow window)
    {
        var list = new List<MonthlyLeadTrendDto>();
        var cursor = new DateTime(window.FromUtc.Year, window.FromUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var endMonth = new DateTime(window.ToUtc.Year, window.ToUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        while (cursor <= endMonth)
        {
            list.Add(new MonthlyLeadTrendDto
            {
                Year = cursor.Year,
                Month = cursor.Month,
                Label = cursor.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                LeadCount = 0,
                ConvertedCount = 0
            });
            cursor = cursor.AddMonths(1);
        }

        return list;
    }

    private sealed record AgentSummaryRow(Guid Id, string FullName, bool IsActive);

    private sealed record LeadMetricSummary(
        int TotalLeads,
        int OpenLeads,
        int ConvertedLeads,
        int LostLeads,
        SalesPerformanceDto Performance,
        IReadOnlyList<LeadStatusCountDto> Distribution);
}
