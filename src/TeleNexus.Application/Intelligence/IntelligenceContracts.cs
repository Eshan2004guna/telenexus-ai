using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Intelligence;

public sealed record RiskSignal(
    string Metric, decimal Value, string Unit, decimal Threshold,
    string Severity, int Points, string PossibleCause, string Recommendation);

public sealed record TowerAssessment(
    Guid TowerId, string TowerCode, string TowerName, string Region,
    string Technology, DateTime TimestampUtc, bool IsSimulated,
    int? HealthScore, int? RiskScore, string RiskLevel, string DataQuality,
    IReadOnlyList<RiskSignal> Signals);

public sealed record IntelligenceSnapshot(
    DateTime EvaluatedAtUtc, DateTime LatestTelemetryAtUtc,
    int ReportingTowers, int ScoredTowers, int CriticalTowers,
    int HighRiskTowers, int StaleTowers, int? AverageHealthScore,
    IReadOnlyList<TowerAssessment> Towers);

public sealed record BaselineSignal(
    string Metric, decimal Value, string Unit, decimal Median,
    decimal MedianAbsoluteDeviation, decimal RobustDeviation, bool IsAnomalous);

public sealed record TowerIntelligenceDetail(
    TowerAssessment Assessment, TowerTelemetryDto Telemetry,
    int BaselineSamples, int MinimumBaselineSamples, string BaselineStatus,
    IReadOnlyList<BaselineSignal> HistoricalSignals,
    IReadOnlyList<TowerTelemetryDto> History);
