namespace TeleNexus.Domain.Entities;

public sealed class NetworkLink
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Guid SourceNodeId { get; set; }

    public Guid TargetNodeId { get; set; }

    public decimal CapacityMbps { get; set; }

    public decimal UtilizationPercent { get; set; }

    public string HealthState { get; set; } = "Unknown";

    public bool IsSimulated { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } =
        DateTime.UtcNow;
}
