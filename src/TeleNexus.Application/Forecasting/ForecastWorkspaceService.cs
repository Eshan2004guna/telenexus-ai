using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Forecasting;

/// <summary>Atomic last-run snapshots, shared across requests for this process only.</summary>
public sealed class ForecastWorkspaceState
{
    private readonly object _sync = new();
    private ForecastReport? _telemetry, _scenario;
    private bool _training;

    public ForecastWorkspace Read()
    {
        lock (_sync) return new(_telemetry, _scenario, _training);
    }
    public bool TryStart()
    {
        lock (_sync)
        {
            if (_training) return false;
            _training = true;
            return true;
        }
    }
    public void Complete(ForecastReport? report)
    {
        lock (_sync)
        {
            if (report is not null)
            {
                if (report.Source == "Telemetry") _telemetry = report;
                else _scenario = report;
            }
            _training = false;
        }
    }
}

public sealed class ForecastWorkspaceService(
    INetworkMonitoringService monitoring, ForecastEngine engine, ForecastWorkspaceState state)
{
    public ForecastWorkspace Read() => state.Read();

    public async Task<ForecastReport?> RunAsync(bool scenario, CancellationToken cancellationToken)
    {
        if (!state.TryStart()) return null;
        ForecastReport? report = null;
        try
        {
            var now = DateTime.UtcNow;
            if (scenario)
                report = engine.Run(ForecastScenario.Generate(now), "Scenario", now, cancellationToken);
            else
            {
                var current = await monitoring.GetCurrentMetricsAsync(cancellationToken);
                var sites = current.Towers.Where(s => s.IsSimulated)
                    .OrderBy(s => s.TowerCode).Take(ForecastEngine.MaxSites).ToArray();
                var samples = new List<TowerTelemetryDto>();
                foreach (var site in sites)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // Read a bounded recent window per reporting simulated site.
                    var history = await monitoring.GetHistoryAsync(site.TowerId, new TelemetryHistoryQuery
                    {
                        Page = 1, PageSize = ForecastEngine.MaxSamplesPerSite,
                        FromUtc = now.AddHours(-24), ToUtc = now
                    }, cancellationToken);
                    samples.AddRange(history.Items);
                }
                report = engine.Run(samples, "Telemetry", now, cancellationToken);
            }
            return report;
        }
        finally
        {
            state.Complete(report);
        }
    }
}
