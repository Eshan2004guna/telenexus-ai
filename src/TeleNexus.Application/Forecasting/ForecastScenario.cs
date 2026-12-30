using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Forecasting;

/// <summary>Deterministic, isolated synthetic benchmark. Never writes to the tower database.</summary>
public static class ForecastScenario
{
    public static IReadOnlyList<TowerTelemetryDto> Generate(DateTime now)
    {
        var rng = new Random(1729);
        var result = new List<TowerTelemetryDto>();
        for (var site = 0; site < 12; site++)
        {
            var id = new Guid(site + 1, 0, 0, new byte[8]);
            for (var i = 0; i <= 216; i++)
            {
                // Staggered multi-hour congestion and recovery cycles.
                var load = Math.Clamp(0.5 + 0.44 * Math.Sin(i * 0.075 + site * 0.65)
                    + (rng.NextDouble() - 0.5) * 0.10, 0, 1);
                var latency = (decimal)(18 + 220 * Math.Pow(load, 3));
                var loss = (decimal)(0.1 + 13 * Math.Pow(load, 4));
                var utilization = (decimal)(25 + 72 * load);
                var availability = (decimal)(100 - 30 * Math.Pow(load, 5));
                result.Add(new TowerTelemetryDto(Guid.Empty, id, $"LAB-{site + 1:00}",
                    $"Scenario tower {site + 1:00}", "Isolated benchmark", "5G",
                    now.AddMinutes((i - 216) * 5), latency, loss, 100, 20, -85, -9, 20,
                    utilization, 100, availability, "Operational", true));
            }
        }
        return result;
    }
}
