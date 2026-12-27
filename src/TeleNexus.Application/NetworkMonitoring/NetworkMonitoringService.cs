using TeleNexus.Application.CellTowers;
using TeleNexus.Domain.Entities;

namespace TeleNexus.Application.NetworkMonitoring;

public sealed class NetworkMonitoringService :
    INetworkMonitoringService
{
    private readonly ICellTowerRepository _towerRepository;

    private readonly INetworkMonitoringRepository
        _monitoringRepository;

    private readonly NetworkTelemetryGenerator _generator;

    private readonly NetworkMonitoringOptions _options;

    public NetworkMonitoringService(
        ICellTowerRepository towerRepository,
        INetworkMonitoringRepository monitoringRepository,
        NetworkTelemetryGenerator generator,
        NetworkMonitoringOptions options)
    {
        _towerRepository = towerRepository;
        _monitoringRepository = monitoringRepository;
        _generator = generator;
        _options = options;
    }

    public async Task<int> GenerateOnceAsync(
        CancellationToken cancellationToken = default)
    {
        var towers = await GetTowersAsync(
            cancellationToken);

        await _monitoringRepository.SyncTopologyAsync(
            towers,
            cancellationToken);

        var timestampUtc = DateTime.UtcNow;

        var telemetry = towers
            .Take(_options.MaxTelemetryRowsPerRun)
            .Select(tower =>
                _generator.Generate(
                    tower,
                    timestampUtc))
            .ToArray();

        await _monitoringRepository.SaveTelemetryAsync(
            telemetry,
            _options.HealthThresholds,
            cancellationToken);

        var cutoffUtc = timestampUtc.AddDays(
            -_options.RetentionDays);

        await _monitoringRepository.PruneTelemetryAsync(
            cutoffUtc,
            cancellationToken);

        return telemetry.Length;
    }

    public Task<CurrentNetworkMetricsDto>
        GetCurrentMetricsAsync(
            CancellationToken cancellationToken = default)
    {
        return _monitoringRepository
            .GetCurrentMetricsAsync(
                cancellationToken);
    }

    public Task<TelemetryHistoryPage> GetHistoryAsync(
        Guid towerId,
        TelemetryHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        return _monitoringRepository.GetHistoryAsync(
            towerId,
            query,
            cancellationToken);
    }

    public Task<NetworkTopologyDto> GetTopologyAsync(
        CancellationToken cancellationToken = default)
    {
        return _monitoringRepository.GetTopologyAsync(
            cancellationToken);
    }

    public Task<IReadOnlyList<RegionalKpiDto>>
        GetRegionalKpisAsync(
            CancellationToken cancellationToken = default)
    {
        return _monitoringRepository
            .GetRegionalKpisAsync(
                cancellationToken);
    }

    public Task<NetworkHealthSummaryDto>
        GetHealthSummaryAsync(
            CancellationToken cancellationToken = default)
    {
        return _monitoringRepository
            .GetHealthSummaryAsync(
                cancellationToken);
    }

    private async Task<IReadOnlyList<CellTower>>
        GetTowersAsync(
            CancellationToken cancellationToken)
    {
        var pageSize = Math.Min(
            100,
            _options.MaxTowersPerRun);

        var result = new List<CellTower>();

        var page = 1;

        while (result.Count <
            _options.MaxTowersPerRun)
        {
            var pageResult =
                await _towerRepository.GetPagedAsync(
                    new CellTowerQuery
                    {
                        Page = page,
                        PageSize = pageSize
                    },
                    cancellationToken);

            result.AddRange(pageResult.Items);

            if (page >= pageResult.TotalPages ||
                result.Count >=
                    _options.MaxTowersPerRun)
            {
                break;
            }

            page++;
        }

        return result
            .Take(_options.MaxTowersPerRun)
            .ToArray();
    }
}
