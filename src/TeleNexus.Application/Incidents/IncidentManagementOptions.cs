namespace TeleNexus.Application.Incidents;

public sealed class IncidentManagementOptions
{
    public const string SectionName =
        "IncidentManagement";

    public bool Enabled { get; set; }

    public bool AllowProductionControl { get; set; }

    public int IntervalSeconds { get; set; } = 30;

    public int RecoveryHysteresisMinutes { get; set; } = 10;

    public int AlertCooldownMinutes { get; set; } = 30;

    public decimal CriticalLatencyMs { get; set; } = 250;

    public decimal HighLatencyMs { get; set; } = 150;

    public decimal MediumLatencyMs { get; set; } = 90;

    public decimal CriticalPacketLossPercent { get; set; } = 15;

    public decimal HighPacketLossPercent { get; set; } = 8;

    public decimal MediumPacketLossPercent { get; set; } = 3;

    public decimal CriticalUtilizationPercent { get; set; } = 95;

    public decimal HighUtilizationPercent { get; set; } = 90;

    public decimal MediumUtilizationPercent { get; set; } = 80;

    public decimal CriticalAvailabilityPercent { get; set; } = 50;

    public decimal HighAvailabilityPercent { get; set; } = 80;

    public decimal MediumAvailabilityPercent { get; set; } = 98;
}
