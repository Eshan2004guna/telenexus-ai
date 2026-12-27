namespace TeleNexus.Domain.Entities;

public sealed class NetworkNode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Region { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public string Technology { get; set; } = string.Empty;

    public string HealthState { get; set; } = "Unknown";

    public bool IsSimulated { get; set; } = true;

    public Guid? TowerId { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime LastSeenAtUtc { get; set; } =
        DateTime.UtcNow;
}
