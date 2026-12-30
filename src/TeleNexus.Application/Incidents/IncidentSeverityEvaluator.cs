using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Incidents;

public static class IncidentSeverityEvaluator
{
    public static string? Evaluate(
        TowerTelemetryDto telemetry,
        IncidentManagementOptions options)
    {
        if (telemetry.PacketLossPercent >=
                options.CriticalPacketLossPercent ||
            telemetry.LatencyMs >=
                options.CriticalLatencyMs ||
            telemetry.NetworkUtilizationPercent >=
                options.CriticalUtilizationPercent ||
            telemetry.AvailabilityPercent <=
                options.CriticalAvailabilityPercent)
        {
            return IncidentSeverities.Critical;
        }

        if (telemetry.PacketLossPercent >=
                options.HighPacketLossPercent ||
            telemetry.LatencyMs >=
                options.HighLatencyMs ||
            telemetry.NetworkUtilizationPercent >=
                options.HighUtilizationPercent ||
            telemetry.AvailabilityPercent <=
                options.HighAvailabilityPercent)
        {
            return IncidentSeverities.High;
        }

        if (telemetry.PacketLossPercent >=
                options.MediumPacketLossPercent ||
            telemetry.LatencyMs >=
                options.MediumLatencyMs ||
            telemetry.NetworkUtilizationPercent >=
                options.MediumUtilizationPercent ||
            telemetry.AvailabilityPercent <=
                options.MediumAvailabilityPercent)
        {
            return IncidentSeverities.Medium;
        }

        return null;
    }
}
