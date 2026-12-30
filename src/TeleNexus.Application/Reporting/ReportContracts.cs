using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Reporting;

public sealed record ReportScope(DateTime FromUtc, DateTime ToUtc, string? Region, bool IsSimulated);
public sealed record ReportIncident(string Severity, string Status, DateTime OpenedAtUtc, DateTime? ResolvedAtUtc);
public sealed record ReportWorkOrder(string Status, DateTime CreatedAtUtc, DateTime? DueAtUtc, DateTime? CompletedAtUtc);
public sealed record ReportData(
    IReadOnlyList<string> AvailableRegions, int RegisteredTowers,
    IReadOnlyList<TowerTelemetryDto> Telemetry,
    IReadOnlyList<ReportIncident> Incidents, IReadOnlyList<ReportWorkOrder> WorkOrders);

public interface IReportRepository
{
    Task<ReportData?> ReadAsync(ReportScope scope, CancellationToken ct);
}

public sealed record ReportKpis(int Samples, int ValidSamples, int ReportingTowers,
    decimal? AverageAvailability, decimal? AverageLatency, decimal? AveragePacketLoss,
    decimal? AverageUtilization, decimal? AverageDownload);
public sealed record RegionalReport(string Region, ReportKpis Kpis);
public sealed record TrendReport(DateTime FromUtc, DateTime ToUtc, ReportKpis Kpis);
public sealed record CountReport(string Label, int Count);
public sealed record IncidentReport(int Opened, int CurrentlyActive, int ResolvedWithinWindow,
    double? AverageResolutionMinutes, IReadOnlyList<CountReport> Severity, IReadOnlyList<CountReport> Status);
public sealed record WorkOrderReport(int Created, int CurrentlyPending, int CurrentlyOverdue,
    int CompletedWithinWindow, double? AverageCompletionMinutes, IReadOnlyList<CountReport> Status);
public sealed record RiskReportRow(string TowerCode, string TowerName, string Region,
    DateTime ObservedAtUtc, string RiskLevel, int? RiskScore);
public sealed record RiskReport(int AssessedTowers, int UnscoredTowers,
    IReadOnlyList<CountReport> Levels, IReadOnlyList<RiskReportRow> HighestRisk);
public sealed record OperationsReport(DateTime GeneratedAtUtc, ReportScope Scope,
    IReadOnlyList<string> AvailableRegions, int RegisteredTowers, ReportKpis Network,
    IReadOnlyList<RegionalReport> Regions, IReadOnlyList<TrendReport> Trend,
    IncidentReport Incidents, WorkOrderReport WorkOrders, RiskReport Risk);
