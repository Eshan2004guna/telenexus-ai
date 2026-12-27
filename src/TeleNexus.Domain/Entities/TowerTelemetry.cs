namespace TeleNexus.Domain.Entities;

public sealed class TowerTelemetry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TowerId { get; set; }

    public DateTime TimestampUtc { get; set; } =
        DateTime.UtcNow;

    public decimal LatencyMs { get; set; }

    public decimal PacketLossPercent { get; set; }

    public decimal DownloadMbps { get; set; }

    public decimal UploadMbps { get; set; }

    public decimal RsrpDbm { get; set; }

    public decimal RsrqDb { get; set; }

    public decimal SinrDb { get; set; }

    public decimal NetworkUtilizationPercent { get; set; }

    public int ConnectedDeviceCount { get; set; }

    public decimal AvailabilityPercent { get; set; }

    public string HealthState { get; set; } = "Unknown";

    public bool IsSimulated { get; set; } = true;
}
