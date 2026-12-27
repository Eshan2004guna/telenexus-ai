using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Api.NetworkMonitoring;

public sealed class NetworkSimulationCoordinator
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly NetworkMonitoringOptions _options;

    private readonly IHostEnvironment _environment;

    private readonly ILogger<NetworkSimulationCoordinator>
        _logger;

    private readonly SemaphoreSlim _generationLock =
        new(1, 1);

    private readonly object _stateLock = new();

    private bool _enabled;

    private bool _isRunning;

    private DateTime? _lastRunAtUtc;

    private DateTime? _nextRunAtUtc;

    private int _generatedTelemetryCount;

    private string? _lastError;

    public NetworkSimulationCoordinator(
        IServiceScopeFactory scopeFactory,
        NetworkMonitoringOptions options,
        IHostEnvironment environment,
        ILogger<NetworkSimulationCoordinator> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _environment = environment;
        _logger = logger;

        _enabled =
            options.Enabled &&
            IsAllowed;
    }

    public bool IsAllowed =>
        _environment.IsDevelopment() ||
        _options.AllowProductionControl;

    public bool Enabled
    {
        get
        {
            lock (_stateLock)
            {
                return _enabled;
            }
        }
    }

    public bool Start()
    {
        if (!IsAllowed)
        {
            return false;
        }

        lock (_stateLock)
        {
            _enabled = true;
            _nextRunAtUtc =
                DateTime.UtcNow.AddSeconds(
                    _options.IntervalSeconds);
        }

        return true;
    }

    public void Stop()
    {
        lock (_stateLock)
        {
            _enabled = false;
            _nextRunAtUtc = null;
        }
    }

    public async Task<int> RunOnceAsync(
        CancellationToken cancellationToken =
            default)
    {
        if (!IsAllowed)
        {
            throw new InvalidOperationException(
                "Network simulation control is disabled.");
        }

        await _generationLock.WaitAsync(
            cancellationToken);

        try
        {
            lock (_stateLock)
            {
                _isRunning = true;
                _lastError = null;
            }

            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var service =
                scope.ServiceProvider.GetRequiredService<
                    INetworkMonitoringService>();

            var generated =
                await service.GenerateOnceAsync(
                    cancellationToken);

            var now = DateTime.UtcNow;

            lock (_stateLock)
            {
                _lastRunAtUtc = now;
                _generatedTelemetryCount += generated;

                _nextRunAtUtc =
                    _enabled
                        ? now.AddSeconds(
                            _options.IntervalSeconds)
                        : null;
            }

            return generated;
        }
        catch (Exception exception)
        {
            lock (_stateLock)
            {
                _lastError =
                    exception.Message;
            }

            _logger.LogError(
                exception,
                "Network telemetry generation failed.");

            throw;
        }
        finally
        {
            lock (_stateLock)
            {
                _isRunning = false;
            }

            _generationLock.Release();
        }
    }

    public SimulationStatusDto GetStatus()
    {
        lock (_stateLock)
        {
            return new SimulationStatusDto(
                _enabled,
                _isRunning,
                IsAllowed,
                _lastRunAtUtc,
                _nextRunAtUtc,
                _generatedTelemetryCount,
                _lastError,
                _options.IntervalSeconds,
                _options.RetentionDays,
                true);
        }
    }
}
