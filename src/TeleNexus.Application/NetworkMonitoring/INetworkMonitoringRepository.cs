using TeleNexus.Domain.Entities;

namespace TeleNexus.Application.NetworkMonitoring;

public interface INetworkMonitoringRepository
{
    Task SyncTopologyAsync(
        IReadOnlyList<CellTower> towers,
        CancellationToken cancellationToken = default);

    Task SaveTelemetryAsync(
        IReadOnlyList<TowerTelemetry> telemetry,
        HealthThresholdOptions thresholds,
        CancellationToken cancellationToken = default);

    Task<int> PruneTelemetryAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default);

    Task<CurrentNetworkMetricsDto> GetCurrentMetricsAsync(
        CancellationToken cancellationToken = default);

    Task<TelemetryHistoryPage> GetHistoryAsync(
        Guid towerId,
        TelemetryHistoryQuery query,
        CancellationToken cancellationToken = default);

    Task<NetworkTopologyDto> GetTopologyAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RegionalKpiDto>> GetRegionalKpisAsync(
        CancellationToken cancellationToken = default);

    Task<NetworkHealthSummaryDto> GetHealthSummaryAsync(
        CancellationToken cancellationToken = default);
}
