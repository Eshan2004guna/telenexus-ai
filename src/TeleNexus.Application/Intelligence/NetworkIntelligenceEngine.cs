using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Intelligence;

/// <summary>
/// Explainable operational risk index. Not a calibrated failure probability.
/// Historical deviations use a one-sided robust score based on earlier samples.
/// </summary>
public sealed class NetworkIntelligenceEngine(
    IncidentManagementOptions incidentOptions,
    NetworkMonitoringOptions monitoringOptions)
{
    public const int BaselineLimit = 60;
    public const int MinimumBaselineSamples = 12;

    private TimeSpan StaleAfter => TimeSpan.FromSeconds(
        Math.Max(300, 3d * Math.Max(1, monitoringOptions.IntervalSeconds)));

    public TowerAssessment Assess(TowerTelemetryDto sample, DateTime now)
    {
        var future = sample.TimestampUtc > now.AddMinutes(1);
        var stale = !future && now - sample.TimestampUtc > StaleAfter;
        var invalid = sample.LatencyMs < 0 ||
            sample.PacketLossPercent is < 0 or > 100 ||
            sample.NetworkUtilizationPercent is < 0 or > 100 ||
            sample.AvailabilityPercent is < 0 or > 100 ||
            sample.HealthState == "Unknown";

        if (future || stale || invalid)
            return new(sample.TowerId, sample.TowerCode, sample.TowerName,
                sample.Region, sample.Technology, sample.TimestampUtc, sample.IsSimulated,
                null, null, "Unknown", future || invalid ? "Invalid" : "Stale", []);

        var signals = new List<RiskSignal>();
        var o = incidentOptions;

        Add("Latency", sample.LatencyMs, "ms", o.MediumLatencyMs,
            o.HighLatencyMs, o.CriticalLatencyMs, true,
            "Possible backhaul delay or queue congestion",
            "Inspect backhaul latency, queue depth and upstream connectivity.");
        Add("Packet loss", sample.PacketLossPercent, "%", o.MediumPacketLossPercent,
            o.HighPacketLossPercent, o.CriticalPacketLossPercent, true,
            "Possible packet drops or link instability",
            "Review link errors, retransmissions and packet-drop counters.");
        Add("Utilization", sample.NetworkUtilizationPercent, "%",
            o.MediumUtilizationPercent, o.HighUtilizationPercent, o.CriticalUtilizationPercent,
            true, "Possible capacity saturation",
            "Review traffic distribution, busy-hour load and available capacity.");
        Add("Availability", sample.AvailabilityPercent, "%",
            o.MediumAvailabilityPercent, o.HighAvailabilityPercent, o.CriticalAvailabilityPercent,
            false, "Possible service interruption",
            "Verify site reachability, power and backhaul alarms.");

        if (sample.HealthState == "Offline")
            signals.Add(new("Recorded state", 0, "", 0, "Critical", 80,
                "Reported offline state; root cause not confirmed",
                "Correlate site alarms and confirm reachability before dispatch."));
        else if (sample.HealthState == "Degraded" && signals.Count == 0)
            signals.Add(new("Recorded state", 0, "", 0, "Medium", 30,
                "Reported degraded state outside the four incident KPIs",
                "Review radio signal quality and additional site metrics."));

        signals = signals.OrderByDescending(s => s.Points).ThenBy(s => s.Metric).ToList();
        // Strongest evidence dominates; additional independent signals can increase urgency.
        var risk = signals.Count == 0 ? 0 : Math.Min(100,
            signals[0].Points + signals.Skip(1).Sum(s => s.Points / 5));
        var level = risk >= 75 ? "Critical" : risk >= 50 ? "High" : risk >= 25 ? "Medium" : "Low";
        return new(sample.TowerId, sample.TowerCode, sample.TowerName,
            sample.Region, sample.Technology, sample.TimestampUtc, sample.IsSimulated,
            100 - risk, risk, level, "Fresh", signals);

        void Add(string metric, decimal value, string unit, decimal medium, decimal high,
            decimal critical, bool higherIsWorse, string cause, string recommendation)
        {
            bool Breached(decimal limit) => higherIsWorse ? value >= limit : value <= limit;
            if (Breached(critical))
                signals.Add(new(metric, value, unit, critical, "Critical", 75, cause, recommendation));
            else if (Breached(high))
                signals.Add(new(metric, value, unit, high, "High", 50, cause, recommendation));
            else if (Breached(medium))
                signals.Add(new(metric, value, unit, medium, "Medium", 25, cause, recommendation));
        }
    }

    public TowerIntelligenceDetail AnalyzeHistory(
        TowerTelemetryDto current, IEnumerable<TowerTelemetryDto> history, DateTime now)
    {
        var prior = history.Where(s => s.TowerId == current.TowerId &&
                s.IsSimulated == current.IsSimulated && s.TimestampUtc < current.TimestampUtc &&
                s.TimestampUtc >= current.TimestampUtc.AddHours(-24) &&
                s.LatencyMs >= 0 && s.PacketLossPercent is >= 0 and <= 100 &&
                s.NetworkUtilizationPercent is >= 0 and <= 100 &&
                s.AvailabilityPercent is >= 0 and <= 100)
            .OrderByDescending(s => s.TimestampUtc).DistinctBy(s => s.TimestampUtc)
            .Take(BaselineLimit).ToArray();

        var signals = new List<BaselineSignal>();
        var assessment = Assess(current, now);
        if (assessment.DataQuality == "Fresh" && prior.Length >= MinimumBaselineSamples)
        {
            Add("Latency", current.LatencyMs, "ms", s => s.LatencyMs, 5m, true);
            Add("Packet loss", current.PacketLossPercent, "%", s => s.PacketLossPercent, 0.5m, true);
            Add("Utilization", current.NetworkUtilizationPercent, "%", s => s.NetworkUtilizationPercent, 3m, true);
            Add("Availability", current.AvailabilityPercent, "%", s => s.AvailabilityPercent, 0.5m, false);
        }

        return new(assessment, current, prior.Length, MinimumBaselineSamples,
            assessment.DataQuality != "Fresh" ? "Unavailable" :
            prior.Length < MinimumBaselineSamples ? "Collecting" : "Ready",
            signals, prior.Reverse().Append(current).ToArray());

        void Add(string name, decimal value, string unit, Func<TowerTelemetryDto, decimal> select,
            decimal minimumScale, bool higherIsWorse)
        {
            var values = prior.Select(select).ToArray();
            var median = Median(values);
            var mad = Median(values.Select(v => Math.Abs(v - median)));
            var harm = higherIsWorse ? value - median : median - value;
            // 1.4826 * MAD is a robust scale estimate; floor prevents zero-MAD blowups.
            var score = Math.Round(Math.Max(0m, harm) / Math.Max(minimumScale, 1.4826m * mad), 2);
            signals.Add(new(name, value, unit, median, mad, score, score >= 3.5m));
        }
    }

    private static decimal Median(IEnumerable<decimal> values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
    }
}
