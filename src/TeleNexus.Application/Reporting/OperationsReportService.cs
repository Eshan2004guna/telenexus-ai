using TeleNexus.Application.Incidents;
using TeleNexus.Application.Intelligence;
using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Reporting;

/// <summary>Bounded aggregation; no database or model mutations.</summary>
public sealed class OperationsReportService(IReportRepository repository, NetworkIntelligenceEngine engine)
{
    public async Task<OperationsReport?> BuildAsync(ReportScope scope, DateTime now, CancellationToken ct)
    {
        var data = await repository.ReadAsync(scope, ct);
        if (data is null) return null; // Refuse partial reports when the row budget is exceeded.
        ct.ThrowIfCancellationRequested();

        var rows = data.Telemetry;
        var regions = rows.GroupBy(r => r.Region).OrderBy(g => g.Key)
            .Select(g => new RegionalReport(g.Key, Summarize(g))).ToArray();
        // Equal-width intervals anchored to the selected start; empty intervals are explicit.
        var interval = TimeSpan.FromMinutes((scope.ToUtc - scope.FromUtc).TotalHours <= 24 ? 60 : 360);
        var buckets = rows.GroupBy(r => (r.TimestampUtc - scope.FromUtc).Ticks / interval.Ticks)
            .ToDictionary(g => g.Key, g => g.ToArray());
        var trend = new List<TrendReport>();
        for (var start = scope.FromUtc; start < scope.ToUtc; start += interval)
        {
            ct.ThrowIfCancellationRequested();
            var end = start + interval < scope.ToUtc ? start + interval : scope.ToUtc;
            var key = (start - scope.FromUtc).Ticks / interval.Ticks;
            trend.Add(new(start, end, Summarize(buckets.GetValueOrDefault(key) ?? [])));
        }

        // Retrospective latest sample per site, not a current/future alarm.
        var assessments = rows.GroupBy(r => r.TowerId)
            .Select(g => g.OrderByDescending(r => r.TimestampUtc).ThenBy(r => r.Id).First())
            .Select(r => IsValid(r) ? engine.Assess(r, r.TimestampUtc) :
                new TowerAssessment(r.TowerId, r.TowerCode, r.TowerName, r.Region, r.Technology,
                    r.TimestampUtc, r.IsSimulated, null, null, "Unknown", "Invalid", []))
            .OrderByDescending(r => r.RiskScore ?? -1).ThenBy(r => r.TowerCode).ToArray();
        var risk = new RiskReport(assessments.Count(r => r.RiskScore.HasValue),
            assessments.Count(r => !r.RiskScore.HasValue),
            Counts(assessments.Select(r => r.RiskLevel)),
            assessments.Where(r => r.RiskScore.HasValue).Take(10)
                .Select(r => new RiskReportRow(r.TowerCode, r.TowerName, r.Region, DateTime.SpecifyKind(r.TimestampUtc, DateTimeKind.Utc),
                    r.RiskLevel, r.RiskScore)).ToArray());

        // Cohort: incidents opened and orders created in [from, to).
        // Status and overdue are current at report time, not a historical status reconstruction.
        var incidents = data.Incidents;
        var resolved = incidents.Where(i => i.ResolvedAtUtc is DateTime end &&
            end >= i.OpenedAtUtc && end < scope.ToUtc).ToArray();
        var incidentSummary = new IncidentReport(incidents.Count,
            incidents.Count(i => i.Status != IncidentStatuses.Resolved && i.Status != IncidentStatuses.Closed),
            resolved.Length, resolved.Length == 0 ? null :
                Math.Round(resolved.Average(i => (i.ResolvedAtUtc!.Value - i.OpenedAtUtc).TotalMinutes), 2),
            Counts(incidents.Select(i => i.Severity)), Counts(incidents.Select(i => i.Status)));

        var orders = data.WorkOrders;
        var completed = orders.Where(w => w.CompletedAtUtc is DateTime end &&
            end >= w.CreatedAtUtc && end < scope.ToUtc).ToArray();
        static bool Pending(ReportWorkOrder w) => w.Status != WorkOrderStatuses.Completed &&
            w.Status != WorkOrderStatuses.Closed && w.Status != WorkOrderStatuses.Cancelled;
        var orderSummary = new WorkOrderReport(orders.Count, orders.Count(Pending),
            orders.Count(w => Pending(w) && w.DueAtUtc is DateTime due && due < now),
            completed.Length, completed.Length == 0 ? null :
                Math.Round(completed.Average(w => (w.CompletedAtUtc!.Value - w.CreatedAtUtc).TotalMinutes), 2),
            Counts(orders.Select(w => w.Status)));
        return new(now, scope, data.AvailableRegions, data.RegisteredTowers, Summarize(rows),
            regions, trend, incidentSummary, orderSummary, risk);
    }

    private static CountReport[] Counts(IEnumerable<string> values) =>
        values.GroupBy(v => v).OrderBy(g => g.Key).Select(g => new CountReport(g.Key, g.Count())).ToArray();

    private static bool IsValid(TowerTelemetryDto r) =>
        r.LatencyMs >= 0 && r.PacketLossPercent is >= 0 and <= 100 &&
        r.NetworkUtilizationPercent is >= 0 and <= 100 && r.AvailabilityPercent is >= 0 and <= 100 &&
        r.DownloadMbps >= 0 && (r.HealthState is "Operational" or "Degraded" or "Offline");

    private static ReportKpis Summarize(IEnumerable<TowerTelemetryDto> source)
    {
        var rows = source.ToArray();
        var valid = rows.Where(IsValid).ToArray();
        decimal? Average(Func<TowerTelemetryDto, decimal> selector) =>
            valid.Length == 0 ? null : Math.Round(valid.Average(selector), 2);
        return new(rows.Length, valid.Length, rows.Select(r => r.TowerId).Distinct().Count(),
            Average(r => r.AvailabilityPercent), Average(r => r.LatencyMs),
            Average(r => r.PacketLossPercent), Average(r => r.NetworkUtilizationPercent),
            Average(r => r.DownloadMbps));
    }
}
