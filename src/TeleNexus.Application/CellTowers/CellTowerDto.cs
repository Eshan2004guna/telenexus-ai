namespace TeleNexus.Application.CellTowers;

public record CellTowerDto(
    Guid Id,
    string TowerCode,
    string Name,
    string Region,
    decimal Latitude,
    decimal Longitude,
    string Technology,
    string Status,
    DateTime CreatedAt
);