using System.Security.Cryptography;
using System.Text;
using TeleNexus.Domain.Entities;

namespace TeleNexus.Application.NetworkMonitoring;

public sealed class NetworkTelemetryGenerator
{
    private readonly NetworkMonitoringOptions _options;

    public NetworkTelemetryGenerator(
        NetworkMonitoringOptions options)
    {
        _options = options;
    }

    public TowerTelemetry Generate(
        CellTower tower,
        DateTime timestampUtc)
    {
        var state = ResolveState(
            tower,
            timestampUtc);

        var profile = ResolveProfile(
            tower.Technology);

        var latency = GenerateDecimal(
            tower,
            timestampUtc,
            "latency",
            profile.MinLatencyMs,
            profile.MaxLatencyMs);

        var packetLoss = GenerateDecimal(
            tower,
            timestampUtc,
            "packet-loss",
            profile.MinPacketLossPercent,
            profile.MaxPacketLossPercent);

        var download = GenerateDecimal(
            tower,
            timestampUtc,
            "download",
            profile.MinDownloadMbps,
            profile.MaxDownloadMbps);

        var upload = GenerateDecimal(
            tower,
            timestampUtc,
            "upload",
            profile.MinUploadMbps,
            profile.MaxUploadMbps);

        var rsrp = GenerateDecimal(
            tower,
            timestampUtc,
            "rsrp",
            profile.MinRsrpDbm,
            profile.MaxRsrpDbm);

        var rsrq = GenerateDecimal(
            tower,
            timestampUtc,
            "rsrq",
            profile.MinRsrqDb,
            profile.MaxRsrqDb);

        var sinr = GenerateDecimal(
            tower,
            timestampUtc,
            "sinr",
            profile.MinSinrDb,
            profile.MaxSinrDb);

        var utilization = GenerateDecimal(
            tower,
            timestampUtc,
            "utilization",
            profile.MinUtilizationPercent,
            profile.MaxUtilizationPercent);

        var connectedDevices = (int)GenerateDecimal(
            tower,
            timestampUtc,
            "devices",
            profile.MinConnectedDevices,
            profile.MaxConnectedDevices);

        var availability = GenerateDecimal(
            tower,
            timestampUtc,
            "availability",
            99.5m,
            100m);

        if (state == "Degraded")
        {
            latency *= 1.45m;
            packetLoss *= 2.2m;
            download *= 0.55m;
            upload *= 0.65m;
            rsrp -= 12m;
            rsrq -= 4m;
            sinr -= 8m;
            utilization = Math.Max(
                utilization,
                _options.HealthThresholds
                    .DegradedNetworkUtilizationPercent);

            availability = Math.Min(
                availability,
                _options.HealthThresholds
                    .DegradedAvailabilityPercent);
        }

        if (state == "Offline")
        {
            latency = 1000m;
            packetLoss = 100m;
            download = 0m;
            upload = 0m;
            rsrp = -140m;
            rsrq = -20m;
            sinr = -10m;
            utilization = 0m;
            connectedDevices = 0;
            availability = 0m;
        }

        var telemetry = new TowerTelemetry
        {
            Id = Guid.NewGuid(),
            TowerId = tower.Id,
            TimestampUtc = timestampUtc,
            LatencyMs = Math.Round(latency, 2),
            PacketLossPercent =
                Math.Round(packetLoss, 2),
            DownloadMbps =
                Math.Round(download, 2),
            UploadMbps =
                Math.Round(upload, 2),
            RsrpDbm = Math.Round(rsrp, 2),
            RsrqDb = Math.Round(rsrq, 2),
            SinrDb = Math.Round(sinr, 2),
            NetworkUtilizationPercent =
                Math.Round(utilization, 2),
            ConnectedDeviceCount =
                connectedDevices,
            AvailabilityPercent =
                Math.Round(availability, 2),
            HealthState = state,
            IsSimulated = true
        };

        TelecomKpiValidator.Validate(telemetry);

        return telemetry;
    }

    private string ResolveState(
        CellTower tower,
        DateTime timestampUtc)
    {
        if (tower.Status == "Offline")
        {
            return "Offline";
        }

        if (tower.Status == "Degraded")
        {
            return "Degraded";
        }

        var bucket = GenerateUnit(
            tower,
            timestampUtc,
            "health");

        if (bucket < 0.03m)
        {
            return "Offline";
        }

        if (bucket < 0.17m)
        {
            return "Degraded";
        }

        return "Operational";
    }

    private decimal GenerateDecimal(
        CellTower tower,
        DateTime timestampUtc,
        string metric,
        decimal minimum,
        decimal maximum)
    {
        var unit = GenerateUnit(
            tower,
            timestampUtc,
            metric);

        return minimum +
            (maximum - minimum) * unit;
    }

    private decimal GenerateUnit(
        CellTower tower,
        DateTime timestampUtc,
        string metric)
    {
        var input =
            $"{_options.Seed}|" +
            $"{tower.Id:N}|" +
            $"{timestampUtc.Ticks}|" +
            metric;

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(input));

        var value =
            (ulong)hash[0] << 56 |
            (ulong)hash[1] << 48 |
            (ulong)hash[2] << 40 |
            (ulong)hash[3] << 32 |
            (ulong)hash[4] << 24 |
            (ulong)hash[5] << 16 |
            (ulong)hash[6] << 8 |
            hash[7];

        return (decimal)(value >> 11) /
            (decimal)(1UL << 53);
    }

    private static TechnologyProfile ResolveProfile(
        string technology)
    {
        var normalized = technology
            .Trim()
            .ToUpperInvariant();

        if (normalized.Contains("5G"))
        {
            return new TechnologyProfile(
                5m,
                35m,
                0.05m,
                2m,
                100m,
                900m,
                20m,
                200m,
                -105m,
                -70m,
                -12m,
                -4m,
                5m,
                35m,
                20m,
                95m,
                100,
                2500);
        }

        if (normalized.Contains("4G"))
        {
            return new TechnologyProfile(
                15m,
                70m,
                0.1m,
                3m,
                20m,
                150m,
                5m,
                40m,
                -110m,
                -75m,
                -14m,
                -5m,
                0m,
                30m,
                20m,
                95m,
                50,
                1500);
        }

        if (normalized.Contains("3G"))
        {
            return new TechnologyProfile(
                40m,
                120m,
                0.5m,
                5m,
                2m,
                20m,
                1m,
                8m,
                -115m,
                -80m,
                -15m,
                -6m,
                -3m,
                25m,
                20m,
                95m,
                30,
                800);
        }

        return new TechnologyProfile(
            80m,
            180m,
            1m,
            8m,
            0.5m,
            5m,
            0.2m,
            2m,
            -120m,
            -85m,
            -16m,
            -7m,
            -5m,
            20m,
            20m,
            95m,
            20,
            500);
    }

    private sealed record TechnologyProfile(
        decimal MinLatencyMs,
        decimal MaxLatencyMs,
        decimal MinPacketLossPercent,
        decimal MaxPacketLossPercent,
        decimal MinDownloadMbps,
        decimal MaxDownloadMbps,
        decimal MinUploadMbps,
        decimal MaxUploadMbps,
        decimal MinRsrpDbm,
        decimal MaxRsrpDbm,
        decimal MinRsrqDb,
        decimal MaxRsrqDb,
        decimal MinSinrDb,
        decimal MaxSinrDb,
        decimal MinUtilizationPercent,
        decimal MaxUtilizationPercent,
        decimal MinConnectedDevices,
        decimal MaxConnectedDevices
    );
}

public static class TelecomKpiValidator
{
    public static void Validate(TowerTelemetry telemetry)
    {
        if (telemetry.LatencyMs < 0 ||
            telemetry.LatencyMs > 1000)
        {
            throw new InvalidOperationException(
                "Generated latency is outside the valid range.");
        }

        if (telemetry.PacketLossPercent < 0 ||
            telemetry.PacketLossPercent > 100)
        {
            throw new InvalidOperationException(
                "Generated packet loss is outside the valid range.");
        }

        if (telemetry.DownloadMbps < 0 ||
            telemetry.UploadMbps < 0 ||
            telemetry.NetworkUtilizationPercent < 0 ||
            telemetry.NetworkUtilizationPercent > 100 ||
            telemetry.AvailabilityPercent < 0 ||
            telemetry.AvailabilityPercent > 100 ||
            telemetry.ConnectedDeviceCount < 0)
        {
            throw new InvalidOperationException(
                "Generated telecommunications KPI is invalid.");
        }

        if (telemetry.RsrpDbm < -140 ||
            telemetry.RsrpDbm > -30 ||
            telemetry.RsrqDb < -20 ||
            telemetry.RsrqDb > 0 ||
            telemetry.SinrDb < -10 ||
            telemetry.SinrDb > 40)
        {
            throw new InvalidOperationException(
                "Generated radio KPI is outside the valid range.");
        }
    }
}
