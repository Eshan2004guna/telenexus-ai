namespace TeleNexus.Application.NetworkMonitoring;

public interface INetworkMonitoringService
{
    Task<int> GenerateOnceAsync(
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
