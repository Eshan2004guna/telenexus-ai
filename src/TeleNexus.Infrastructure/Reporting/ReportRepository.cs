using Microsoft.EntityFrameworkCore;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Application.Reporting;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Infrastructure.Reporting;

public sealed class ReportRepository(TeleNexusDbContext db) : IReportRepository
{
    public const int TelemetryLimit = 100_000;
    public const int WorkflowLimit = 10_000;

    public async Task<ReportData?> ReadAsync(ReportScope scope, CancellationToken ct)
    {
        var allTowers = db.CellTowers.AsNoTracking();
        var availableRegions = await allTowers.Select(t => t.Region).Distinct().OrderBy(x => x).ToArrayAsync(ct);
        var towers = allTowers.Where(t => scope.Region == null || t.Region == scope.Region);
        var registered = await towers.CountAsync(ct);
        // Project bounded records, then aggregate in application code for PostgreSQL and SQLite parity.
        var samples = await (from s in db.TowerTelemetry.AsNoTracking()
            join t in towers on s.TowerId equals t.Id
            where s.IsSimulated == scope.IsSimulated && s.TimestampUtc >= scope.FromUtc && s.TimestampUtc < scope.ToUtc
            select new TowerTelemetryDto(s.Id, t.Id, t.TowerCode, t.Name, t.Region, t.Technology,
                s.TimestampUtc, s.LatencyMs, s.PacketLossPercent, s.DownloadMbps, s.UploadMbps,
                s.RsrpDbm, s.RsrqDb, s.SinrDb, s.NetworkUtilizationPercent, s.ConnectedDeviceCount,
                s.AvailabilityPercent, s.HealthState, s.IsSimulated))
            .Take(TelemetryLimit + 1).ToArrayAsync(ct);
        if (samples.Length > TelemetryLimit) return null;

        var incidents = await (from i in db.Incidents.AsNoTracking()
            join t in towers on i.TowerId equals t.Id
            where i.IsSimulated == scope.IsSimulated && i.OpenedAtUtc >= scope.FromUtc && i.OpenedAtUtc < scope.ToUtc
            select new ReportIncident(i.Severity, i.Status, i.OpenedAtUtc, i.ResolvedAtUtc))
            .Take(WorkflowLimit + 1).ToArrayAsync(ct);
        if (incidents.Length > WorkflowLimit) return null;

        // Work orders inherit their linked incident's simulation flag.
        var orders = await (from w in db.WorkOrders.AsNoTracking()
            join i in db.Incidents.AsNoTracking() on w.IncidentId equals i.Id
            join t in towers on w.TowerId equals t.Id
            where i.IsSimulated == scope.IsSimulated && w.CreatedAtUtc >= scope.FromUtc && w.CreatedAtUtc < scope.ToUtc
            select new ReportWorkOrder(w.Status, w.CreatedAtUtc, w.DueAtUtc, w.CompletedAtUtc))
            .Take(WorkflowLimit + 1).ToArrayAsync(ct);
        if (orders.Length > WorkflowLimit) return null;

        return new(availableRegions, registered, samples, incidents, orders);
    }
}
