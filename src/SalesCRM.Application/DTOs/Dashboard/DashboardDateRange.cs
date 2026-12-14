namespace SalesCRM.Application.DTOs.Dashboard;

public enum DashboardDateRange
{
    Last7Days = 1,
    Last30Days = 2,
    Last90Days = 3,
    CurrentYear = 4
}

public sealed record DashboardDateWindow(
    DashboardDateRange Range,
    string Key,
    string Label,
    DateTime FromUtc,
    DateTime ToUtc);

/// <summary>
/// Parses and resolves validated UTC date boundaries for dashboard queries.
/// </summary>
public static class DashboardDateRangeHelper
{
    public static bool TryParse(string? rangeValue, out DashboardDateRange range)
    {
        if (string.IsNullOrWhiteSpace(rangeValue))
        {
            range = DashboardDateRange.Last30Days;
            return true;
        }

        switch (rangeValue.Trim().ToLowerInvariant())
        {
            case "last7days":
            case "7d":
                range = DashboardDateRange.Last7Days;
                return true;
            case "last30days":
            case "30d":
                range = DashboardDateRange.Last30Days;
                return true;
            case "last90days":
            case "90d":
                range = DashboardDateRange.Last90Days;
                return true;
            case "currentyear":
            case "ytd":
                range = DashboardDateRange.CurrentYear;
                return true;
            default:
                range = default;
                return false;
        }
    }

    public static DashboardDateWindow ResolveWindow(DashboardDateRange range, DateTime? utcNowOverride = null)
    {
        var utcNow = (utcNowOverride ?? DateTime.UtcNow);
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            utcNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        }

        return range switch
        {
            DashboardDateRange.Last7Days => new DashboardDateWindow(
                range,
                "last7Days",
                "Last 7 days",
                utcNow.AddDays(-7),
                utcNow),
            DashboardDateRange.Last30Days => new DashboardDateWindow(
                range,
                "last30Days",
                "Last 30 days",
                utcNow.AddDays(-30),
                utcNow),
            DashboardDateRange.Last90Days => new DashboardDateWindow(
                range,
                "last90Days",
                "Last 90 days",
                utcNow.AddDays(-90),
                utcNow),
            DashboardDateRange.CurrentYear => new DashboardDateWindow(
                range,
                "currentYear",
                "Current year",
                new DateTime(utcNow.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                utcNow),
            _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Unsupported dashboard date range.")
        };
    }
}
