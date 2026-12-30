using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Intelligence;

public sealed class NetworkIntelligenceService(
    INetworkMonitoringService monitoring,
    NetworkIntelligenceEngine engine)
{
    public async Task<IntelligenceSnapshot> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var current = await monitoring.GetCurrentMetricsAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var towers = current.Towers
            .Select(sample => engine.Assess(sample, now))
            .OrderByDescending(t => t.RiskScore ?? -1)
            .ThenBy(t => t.TowerCode).ToArray();
        var scored = towers.Where(t => t.HealthScore.HasValue).ToArray();
        return new(now, current.GeneratedAtUtc, towers.Length, scored.Length,
            towers.Count(t => t.RiskLevel == "Critical"),
            towers.Count(t => t.RiskLevel == "High"),
            towers.Count(t => t.DataQuality == "Stale"),
            scored.Length == 0 ? null : (int)Math.Round(scored.Average(t => t.HealthScore!.Value)),
            towers);
    }

    public async Task<TowerIntelligenceDetail?> GetTowerAsync(
        Guid towerId, CancellationToken cancellationToken)
    {
        // Read latest row once, then anchor the history window to that exact sample.
        var latest = await monitoring.GetHistoryAsync(towerId,
            new TelemetryHistoryQuery { Page = 1, PageSize = 1 }, cancellationToken);
        var current = latest.Items.FirstOrDefault();
        if (current is null) return null;

        var history = await monitoring.GetHistoryAsync(towerId,
            new TelemetryHistoryQuery
            {
                Page = 1, PageSize = NetworkIntelligenceEngine.BaselineLimit + 1,
                FromUtc = current.TimestampUtc.AddHours(-24),
                ToUtc = current.TimestampUtc
            }, cancellationToken);
        return engine.AnalyzeHistory(current, history.Items, DateTime.UtcNow);
    }
}
