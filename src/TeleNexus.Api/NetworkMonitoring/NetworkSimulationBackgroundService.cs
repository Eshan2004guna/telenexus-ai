using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Api.NetworkMonitoring;

public sealed class NetworkSimulationBackgroundService :
    BackgroundService
{
    private readonly NetworkSimulationCoordinator
        _coordinator;

    private readonly NetworkMonitoringOptions _options;

    private readonly ILogger<
        NetworkSimulationBackgroundService> _logger;

    public NetworkSimulationBackgroundService(
        NetworkSimulationCoordinator coordinator,
        NetworkMonitoringOptions options,
        ILogger<
            NetworkSimulationBackgroundService> logger)
    {
        _coordinator = coordinator;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var interval =
            TimeSpan.FromSeconds(
                Math.Max(
                    1,
                    _options.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            if (_coordinator.Enabled)
            {
                try
                {
                    await _coordinator.RunOnceAsync(
                        stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "Scheduled network telemetry generation failed.");
                }
            }

            try
            {
                await Task.Delay(
                    interval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
