namespace TeleNexus.Domain.Entities;

public class CellTower
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TowerCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Region { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public string Technology { get; set; } = string.Empty;

    public string Status { get; set; } = "Unknown";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}