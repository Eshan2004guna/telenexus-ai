namespace TeleNexus.Application.NetworkMonitoring;

public sealed class NetworkMonitoringOptions
{
    public const string SectionName =
        "NetworkMonitoring";

    public bool Enabled { get; set; }

    public bool AllowProductionControl { get; set; }

    public int IntervalSeconds { get; set; } = 30;

    public int Seed { get; set; } = 20261227;

    public int MaxTowersPerRun { get; set; } = 500;

    public int MaxTelemetryRowsPerRun { get; set; } = 500;

    public int RetentionDays { get; set; } = 30;

    public HealthThresholdOptions HealthThresholds { get; set; } =
        new();
}

public sealed class HealthThresholdOptions
{
    public decimal DegradedLatencyMs { get; set; } = 90;

    public decimal DegradedPacketLossPercent { get; set; } = 3;

    public decimal DegradedNetworkUtilizationPercent { get; set; } =
        80;

    public decimal DegradedRsrpDbm { get; set; } = -105;

    public decimal DegradedAvailabilityPercent { get; set; } =
        98;

    public decimal OfflinePacketLossPercent { get; set; } = 100;

    public decimal OfflineAvailabilityPercent { get; set; } = 20;

    public decimal LinkDegradedUtilizationPercent { get; set; } =
        80;

    public decimal LinkOfflineUtilizationPercent { get; set; } =
        95;
}
