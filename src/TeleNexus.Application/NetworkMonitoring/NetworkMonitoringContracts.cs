using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.NetworkMonitoring;

public sealed record TowerTelemetryDto(
    Guid Id,
    Guid TowerId,
    string TowerCode,
    string TowerName,
    string Region,
    string Technology,
    DateTime TimestampUtc,
    decimal LatencyMs,
    decimal PacketLossPercent,
    decimal DownloadMbps,
    decimal UploadMbps,
    decimal RsrpDbm,
    decimal RsrqDb,
    decimal SinrDb,
    decimal NetworkUtilizationPercent,
    int ConnectedDeviceCount,
    decimal AvailabilityPercent,
    string HealthState,
    bool IsSimulated
);

public sealed record CurrentNetworkMetricsDto(
    DateTime GeneratedAtUtc,
    IReadOnlyList<TowerTelemetryDto> Towers
);

public sealed record NetworkNodeDto(
    Guid Id,
    string Key,
    string Name,
    string Region,
    decimal Latitude,
    decimal Longitude,
    string Technology,
    string HealthState,
    Guid? TowerId,
    bool IsSimulated
);

public sealed record NetworkLinkDto(
    Guid Id,
    string Key,
    string Name,
    Guid SourceNodeId,
    Guid TargetNodeId,
    decimal CapacityMbps,
    decimal UtilizationPercent,
    string HealthState,
    bool IsSimulated
);

public sealed record NetworkTopologyDto(
    IReadOnlyList<NetworkNodeDto> Nodes,
    IReadOnlyList<NetworkLinkDto> Links,
    bool IsSimulated
);

public sealed record RegionalKpiDto(
    string Region,
    int TowerCount,
    decimal AverageLatencyMs,
    decimal AveragePacketLossPercent,
    decimal AverageDownloadMbps,
    decimal AverageUploadMbps,
    decimal AverageNetworkUtilizationPercent,
    decimal AverageAvailabilityPercent,
    int ConnectedDeviceCount,
    string HealthState,
    bool IsSimulated
);

public sealed record NetworkHealthSummaryDto(
    int TotalTowers,
    int OperationalTowers,
    int DegradedTowers,
    int OfflineTowers,
    int UnknownTowers,
    decimal AverageAvailabilityPercent,
    decimal AverageNetworkUtilizationPercent,
    bool IsSimulated
);

public sealed record SimulationStatusDto(
    bool Enabled,
    bool IsRunning,
    bool IsAllowed,
    DateTime? LastRunAtUtc,
    DateTime? NextRunAtUtc,
    int GeneratedTelemetryCount,
    string? LastError,
    int IntervalSeconds,
    int RetentionDays,
    bool IsSimulated
);

public sealed class TelemetryHistoryQuery
{
    [Range(1, 10000)]
    public int Page { get; set; } = 1;

    [Range(1, 500)]
    public int PageSize { get; set; } = 100;

    public DateTime? FromUtc { get; set; }

    public DateTime? ToUtc { get; set; }
}

public sealed record TelemetryHistoryPage(
    IReadOnlyList<TowerTelemetryDto> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)PageSize);
}
