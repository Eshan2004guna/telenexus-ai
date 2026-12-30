using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Incidents;

namespace TeleNexus.Api.Incidents;

public sealed class IncidentGenerationBackgroundService :
    BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly IncidentManagementOptions _options;

    private readonly IHostEnvironment _environment;

    private readonly ILogger<
        IncidentGenerationBackgroundService> _logger;

    public IncidentGenerationBackgroundService(
        IServiceScopeFactory scopeFactory,
        IncidentManagementOptions options,
        IHostEnvironment environment,
        ILogger<
            IncidentGenerationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _environment = environment;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var isAllowed =
            _environment.IsDevelopment() ||
            _options.AllowProductionControl;

        if (!_options.Enabled ||
            !isAllowed)
        {
            return;
        }

        var interval =
            TimeSpan.FromSeconds(
                Math.Max(
                    1,
                    _options.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var service =
                    scope.ServiceProvider.GetRequiredService<
                        IIncidentManagementService>();

                await service
                    .GenerateFromTelemetryAsync(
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
                    "Automatic incident generation failed.");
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
