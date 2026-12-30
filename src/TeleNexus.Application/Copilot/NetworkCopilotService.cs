using System.Globalization;
using TeleNexus.Application.Forecasting;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.Intelligence;

namespace TeleNexus.Application.Copilot;

/// <summary>Bounded, read-only decision support. No external AI, training or mutation.</summary>
public sealed class NetworkCopilotService(
    NetworkIntelligenceService intelligence,
    IIncidentManagementService incidents,
    ForecastWorkspaceService forecasts)
{
    private static readonly string[] Prompts =
    [
        "How is the network?", "Which towers are highest risk?",
        "Show active incidents", "Show work orders", "Show forecast status",
        "Show scenario benchmark"
    ];

    private static CopilotAnswer Reply(string intent, string answer,
        IReadOnlyList<CopilotEvidence>? evidence = null,
        IReadOnlyList<string>? followUps = null) =>
        new(intent, answer, DateTime.UtcNow, evidence ?? [], followUps ?? Prompts);

    // Match a finite allowlist. Unrecognized or compound commands never run queries.
    public async Task<CopilotAnswer> AskAsync(string question, CancellationToken ct)
    {
        var q = string.Join(" ", question.Split((char[]?)null,
            StringSplitOptions.RemoveEmptyEntries)).TrimEnd('?').ToLowerInvariant();

        return q switch
        {
            "how is the network" or "network health" or "network summary" or "network status"
                => await HealthAsync(ct),
            "which towers are highest risk" or "highest risk towers" or "high risk towers"
                => await RiskAsync(ct),
            "show active incidents" or "active incidents" or "incident summary"
                => await IncidentsAsync(ct),
            "show work orders" or "work orders" or "work order summary"
                => await WorkOrdersAsync(ct),
            "show forecast status" or "forecast status" or "forecast"
                => Forecast(false),
            "show scenario benchmark" or "scenario benchmark"
                => Forecast(true),
            _ when q.StartsWith("explain tower ", StringComparison.Ordinal)
                => await ExplainAsync(q["explain tower ".Length..], ct),
            _ => Reply("help", "I can answer the supported network questions below or explain a reporting tower by exact code (for example, Explain tower followed by its tower code). I do not execute commands, change records, or send data to an external AI service.")
        };
    }

    private async Task<CopilotAnswer> HealthAsync(CancellationToken ct)
    {
        var s = await intelligence.GetCurrentAsync(ct);
        var average = s.AverageHealthScore is int score ? $"{score}/100" : "Unavailable";
        var source = SourceLabel(s.Towers);
        return Reply("health", s.ReportingTowers == 0
            ? "No tower telemetry is available. Check Network Topology and the simulator."
            : $"Average health: {average}. {s.ScoredTowers} of {s.ReportingTowers} reporting towers have valid fresh scores; {s.CriticalTowers} critical and {s.HighRiskTowers} high risk. Unscored sites are not assumed healthy. Data: {source}.",
            [
                new("Average health", average, "Fresh, valid assessments only.", source, "/intelligence", s.EvaluatedAtUtc),
                new("Reporting towers", $"{s.ReportingTowers}", $"{s.ScoredTowers} scored; {s.StaleTowers} stale; {s.ReportingTowers - s.ScoredTowers} total unscored.",
                    source, "/topology", s.EvaluatedAtUtc),
                new("Critical / high risk", $"{s.CriticalTowers} / {s.HighRiskTowers}", "Risk index, not failure probability.", source, "/intelligence", s.EvaluatedAtUtc)
            ]);
    }

    private static string SourceLabel(IReadOnlyList<TowerAssessment> towers) =>
        towers.Count == 0 ? "No telemetry" : towers.All(t => t.IsSimulated) ? "Simulated telemetry" :
        towers.All(t => !t.IsSimulated) ? "Recorded non-simulated telemetry" : "Mixed recorded and simulated telemetry";

    private static string SourceLabel(TowerAssessment t) =>
        t.IsSimulated ? "Simulated telemetry" : "Recorded non-simulated telemetry";

    private async Task<CopilotAnswer> RiskAsync(CancellationToken ct)
    {
        var s = await intelligence.GetCurrentAsync(ct);
        var top = s.Towers.Where(t => t.RiskScore.HasValue)
            .OrderByDescending(t => t.RiskScore).ThenBy(t => t.TowerCode).Take(5).ToArray();
        return Reply("risk", top.Length == 0
            ? "No valid fresh risk scores are available yet."
            : $"Showing the {top.Length} highest scored reporting towers. {s.CriticalTowers} are critical and {s.HighRiskTowers} high risk across the snapshot. Scores are operational risk indices, not probabilities of physical failure.",
            top.Select(t => new CopilotEvidence(t.TowerName, $"{t.RiskScore}/100 · {t.RiskLevel}",
                $"{t.TowerCode} · {t.Region} · {t.DataQuality}. " +
                (t.Signals.FirstOrDefault() is { } signal ? $"Signal: {signal.Metric}." : "No threshold breach recorded."),
                SourceLabel(t), "/intelligence", t.TimestampUtc)).ToArray(),
            top.Select(t => $"Explain tower {t.TowerCode}").Concat(Prompts).Take(8).ToArray());
    }

    private async Task<CopilotAnswer> ExplainAsync(string code, CancellationToken ct)
    {
        // Only a single exact identifier is accepted. Never interpret a command as a tower code.
        if (code.Length > 100 || code.Length == 0 ||
            code.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            return Reply("help", "Enter one exact tower code after Explain tower. You can find codes in the risk list or on the Infrastructure page.");

        var snapshot = await intelligence.GetCurrentAsync(ct);
        var match = snapshot.Towers.SingleOrDefault(t =>
            string.Equals(t.TowerCode, code, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            return Reply("tower", "No reporting tower matches that exact code. Check the Infrastructure page or request the highest-risk towers.");
        var detail = await intelligence.GetTowerAsync(match.TowerId, ct);
        if (detail is null)
            return Reply("tower", "No recorded telemetry is available for that tower.");
        var t = detail.Assessment;
        var evidence = new List<CopilotEvidence>
        {
            new(t.TowerName, t.RiskScore is int risk ? $"{risk}/100 · {t.RiskLevel}" : "Unscored",
                $"{t.TowerCode} · {t.Region} · {t.Technology} · {t.DataQuality}",
                SourceLabel(t), "/intelligence", t.TimestampUtc),
            new("Historical baseline", detail.BaselineStatus,
                $"{detail.BaselineSamples} samples; minimum {detail.MinimumBaselineSamples}. Anomalies require engineer verification.",
                SourceLabel(t), "/intelligence", t.TimestampUtc)
        };
        if (t.DataQuality == "Fresh")
        {
            evidence.AddRange(t.Signals.OrderByDescending(s => s.Points).Take(6).Select(s =>
                new CopilotEvidence(s.Metric, $"{s.Value.ToString(CultureInfo.InvariantCulture)} {s.Unit}".Trim(),
                    $"{s.Severity}. Possible cause: {s.PossibleCause} Suggested check: {s.Recommendation}",
                    SourceLabel(t), "/intelligence", t.TimestampUtc)));
            evidence.AddRange(detail.HistoricalSignals.Where(s => s.IsAnomalous).Take(4).Select(s =>
                new CopilotEvidence($"Historical anomaly: {s.Metric}",
                    $"{s.Value.ToString(CultureInfo.InvariantCulture)} {s.Unit}",
                    $"Historical median: {s.Median.ToString(CultureInfo.InvariantCulture)} {s.Unit}. Statistical deviation is not a verified cause.",
                    SourceLabel(t), "/intelligence", t.TimestampUtc)));
        }
        return Reply("tower", t.DataQuality != "Fresh"
            ? $"{t.TowerName} has {t.DataQuality.ToLowerInvariant()} data. Collect fresh valid telemetry before prioritizing this site."
            : $"{t.TowerName}: {t.RiskLevel} operational risk, health {t.HealthScore}/100. {t.Signals.Count} threshold signals and {detail.HistoricalSignals.Count(s => s.IsAnomalous)} historical anomalies. Review the evidence; suggested causes are not confirmed diagnoses.", evidence);
    }

    private async Task<CopilotAnswer> IncidentsAsync(CancellationToken ct)
    {
        var d = await incidents.GetIncidentDashboardAsync(ct);
        var source = d.IsSimulated ? "Simulated incident summary" : "Incident summary";
        return Reply("incidents",
            $"There are {d.ActiveIncidentCount} active incidents, including {d.CriticalIncidentCount} critical and {d.HighIncidentCount} high severity incidents. Review critical incidents first.",
            [
                new("Active incidents", $"{d.ActiveIncidentCount}", "Dashboard count.", source, "/incidents"),
                new("Critical / high", $"{d.CriticalIncidentCount} / {d.HighIncidentCount}", "Recorded incident severity.", source, "/incidents"),
                new("Pending work orders", $"{d.PendingWorkOrderCount}", "Dashboard count.", source, "/work-orders")
            ]);
    }

    private async Task<CopilotAnswer> WorkOrdersAsync(CancellationToken ct)
    {
        var d = await incidents.GetWorkOrderDashboardAsync(ct);
        var source = d.IsSimulated ? "Simulated work-order summary" : "Work-order summary";
        return Reply("work-orders", $"{d.OpenCount} open, {d.AssignedCount} assigned and {d.InProgressCount} in progress; {d.OverdueCount} overdue. Review overdue assignments and their linked incidents.",
            [
                new("Open / assigned", $"{d.OpenCount} / {d.AssignedCount}", "Recorded workflow states.", source, "/work-orders"),
                new("In progress", $"{d.InProgressCount}", "Recorded workflow state.", source, "/work-orders"),
                new("Overdue", $"{d.OverdueCount}", "Dashboard overdue count.", source, "/work-orders")
            ]);
    }

    private CopilotAnswer Forecast(bool scenario)
    {
        var w = forecasts.Read();
        var report = scenario ? w.Scenario : w.Telemetry;
        var intent = scenario ? "benchmark" : "forecast";
        var source = scenario ? "Isolated synthetic scenario benchmark" : "Stored simulated telemetry model";
        if (report is null)
            return Reply(intent, $"{source}: no completed run is cached. {(w.IsTraining ? "A run is in progress." : "An administrator can run it on Predictive Analytics.")}");
        var evidence = new List<CopilotEvidence>
        {
            new("Run status", report.Status, $"{report.TrainingRows} training and {report.TestRows} holdout examples; {report.PurgedRows} purged.", source, "/predictive", report.CompletedAtUtc)
        };
        if (report.ModelMetrics is { } model && report.PersistenceMetrics is { } baseline)
            evidence.Add(new("Holdout F1", $"{model.F1:P1}",
                $"Persistence baseline {baseline.F1:P1}. Evaluation is on simulated data, not field-validated performance.", source, "/predictive", report.CompletedAtUtc));
        var now = DateTime.UtcNow;
        // Scenario predictions are never presented as operational alerts.
        var future = scenario ? Array.Empty<TowerForecast>() : report.Forecasts.Where(f => f.ForecastAtUtc > now && f.ObservedAtUtc <= now).ToArray();
        var elevated = future.Where(f => f.ForecastClass == "Elevated").OrderByDescending(f => f.Score).ToArray();
        foreach (var f in elevated.Take(5))
            evidence.Add(new(f.TowerName, $"{f.Score:F1}/100",
                $"Elevated simulated KPI model score. Target {f.ForecastAtUtc:u}; uncalibrated, not equipment-failure probability.",
                source, "/predictive", f.ObservedAtUtc));
        return Reply(intent, $"{source}: {report.Status}. " +
            (scenario ? "This benchmark is isolated and does not represent operational tower forecasts." :
             report.Status != "Ready" ? "Insufficient eligible separated history or class diversity; no reliable forecast is presented." :
             future.Length == 0 ? "No unexpired forward targets are cached. Collect fresh samples and rerun the model." :
             $"{elevated.Length} of {future.Length} unexpired cached targets are elevated. Check observation times and retrain for updated forecasts.") +
            (w.IsTraining ? " A new run is in progress." : ""), evidence);
    }
}
