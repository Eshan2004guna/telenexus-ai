using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Api.NetworkMonitoring;
using TeleNexus.Application.Auth;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/network-monitoring")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class NetworkMonitoringController :
    ControllerBase
{
    private readonly INetworkMonitoringService
        _monitoringService;

    private readonly NetworkSimulationCoordinator
        _coordinator;

    private readonly TeleNexusDbContext _dbContext;

    public NetworkMonitoringController(
        INetworkMonitoringService monitoringService,
        NetworkSimulationCoordinator coordinator,
        TeleNexusDbContext dbContext)
    {
        _monitoringService = monitoringService;
        _coordinator = coordinator;
        _dbContext = dbContext;
    }

    [HttpGet("current")]
    public async Task<
        ActionResult<CurrentNetworkMetricsDto>>
        GetCurrent(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _monitoringService
                .GetCurrentMetricsAsync(
                    cancellationToken));
    }

    [HttpGet("towers/{towerId:guid}/history")]
    public async Task<
        ActionResult<TelemetryHistoryPage>>
        GetHistory(
            Guid towerId,
            [FromQuery] TelemetryHistoryQuery query,
            CancellationToken cancellationToken)
    {
        return Ok(
            await _monitoringService.GetHistoryAsync(
                towerId,
                query,
                cancellationToken));
    }

    [HttpGet("topology")]
    public async Task<ActionResult<NetworkTopologyDto>>
        GetTopology(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _monitoringService.GetTopologyAsync(
                cancellationToken));
    }

    [HttpGet("regions")]
    public async Task<
        ActionResult<IReadOnlyList<RegionalKpiDto>>>
        GetRegional(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _monitoringService
                .GetRegionalKpisAsync(
                    cancellationToken));
    }

    [HttpGet("health")]
    public async Task<
        ActionResult<NetworkHealthSummaryDto>>
        GetHealth(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _monitoringService
                .GetHealthSummaryAsync(
                    cancellationToken));
    }

    [HttpGet("simulation")]
    public ActionResult<SimulationStatusDto>
        GetSimulationStatus()
    {
        return Ok(_coordinator.GetStatus());
    }

    [HttpPost("simulation/start")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .NetworkMonitoringControl)]
    public async Task<IActionResult> StartSimulation(
        CancellationToken cancellationToken)
    {
        if (!_coordinator.Start())
        {
            return Conflict(new
            {
                message =
                    "Simulation control is disabled in this environment."
            });
        }

        await RecordControlAuditAsync(
            "SimulationStarted",
            cancellationToken);

        return Ok(_coordinator.GetStatus());
    }

    [HttpPost("simulation/stop")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .NetworkMonitoringControl)]
    public async Task<IActionResult> StopSimulation(
        CancellationToken cancellationToken)
    {
        _coordinator.Stop();

        await RecordControlAuditAsync(
            "SimulationStopped",
            cancellationToken);

        return Ok(_coordinator.GetStatus());
    }

    [HttpPost("simulation/run")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .NetworkMonitoringControl)]
    public async Task<IActionResult> RunSimulation(
        CancellationToken cancellationToken)
    {
        try
        {
            var generated =
                await _coordinator.RunOnceAsync(
                    cancellationToken);

            await RecordControlAuditAsync(
                "SimulationRun",
                cancellationToken);

            return Ok(new
            {
                generatedTelemetryCount =
                    generated,
                status =
                    _coordinator.GetStatus()
            });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new
            {
                message = exception.Message
            });
        }
    }

    private async Task RecordControlAuditAsync(
        string action,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var actorId))
        {
            return;
        }

        _dbContext.AuditLogEntries.Add(
            new AuditLogEntry
            {
                Id = Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow,
                ActorUserId = actorId,
                Action = action,
                TargetUserId = actorId,
                TargetEmail = null,
                Details = "{\"simulated\":true}"
            });

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }
}
