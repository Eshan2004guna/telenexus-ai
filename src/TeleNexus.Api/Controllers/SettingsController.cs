using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Api.Auth;
using TeleNexus.Api.Deployment;
using TeleNexus.Api.NetworkMonitoring;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/settings")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(
    TeleNexusDbContext db, JwtSettings jwt, NetworkMonitoringOptions monitoring,
    IncidentManagementOptions incidents, NetworkSimulationCoordinator coordinator,
    IHostEnvironment environment, DeploymentSecurity deployment) : ControllerBase
{
    [HttpGet("session")]
    public async Task<IActionResult> SessionInfo(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId) ||
            !Guid.TryParse(User.FindFirst("sid")?.Value, out var sessionId))
            return Unauthorized();

        var now = DateTime.UtcNow;
        // No caller-supplied identifiers; only the authenticated account's current valid session.
        var session = await (
            from s in db.AuthSessions.AsNoTracking()
            join u in db.Users.AsNoTracking() on s.UserId equals u.Id
            where s.Id == sessionId && s.UserId == userId && s.RevokedAtUtc == null &&
                s.ExpiresAtUtc > now && u.IsActive && !u.TwoFactorEnabled &&
                s.SecurityStamp != "" && s.SecurityStamp == u.SecurityStamp
            select new { s.CreatedAtUtc, s.ExpiresAtUtc }).SingleOrDefaultAsync(ct);
        if (session is null) return Unauthorized();

        return Ok(new
        {
            createdAtUtc = DateTime.SpecifyKind(session.CreatedAtUtc, DateTimeKind.Utc),
            expiresAtUtc = DateTime.SpecifyKind(session.ExpiresAtUtc, DateTimeKind.Utc),
            accessTokenLifetimeMinutes = jwt.AccessTokenLifetime.TotalMinutes
        });
    }

    [HttpGet("system")]
    [Authorize(Policy = AuthorizationPolicyNames.NetworkMonitoringControl)]
    public async Task<IActionResult> SystemInfo(CancellationToken ct)
    {
        var databaseConnected = await db.Database.CanConnectAsync(ct);
        var status = coordinator.GetStatus();
        // Explicit allowlist: never serialize IConfiguration, JWT settings, credentials,
        // raw exceptions, tokens, connection strings, filesystem paths or identity objects.
        return Ok(new
        {
            environment = environment.EnvironmentName,
            generatedAtUtc = DateTime.UtcNow,
            databaseConnected,
            localPasswordLoginEnabled = deployment.LocalPasswordLoginEnabled,
            accessTokenLifetimeMinutes = jwt.AccessTokenLifetime.TotalMinutes,
            simulation = new
            {
                status.Enabled, status.IsRunning, status.IsAllowed, status.LastRunAtUtc,
                status.NextRunAtUtc, status.GeneratedTelemetryCount,
                hasError = !string.IsNullOrWhiteSpace(status.LastError),
                status.IntervalSeconds, status.RetentionDays,
                monitoring.MaxTowersPerRun, monitoring.MaxTelemetryRowsPerRun,
                configuredEnabled = monitoring.Enabled
            },
            incidentGeneration = new
            {
                configuredEnabled = incidents.Enabled,
                effectiveEnabled = incidents.Enabled &&
                    (environment.IsDevelopment() || incidents.AllowProductionControl),
                intervalSeconds = Math.Max(1, incidents.IntervalSeconds),
                incidents.RecoveryHysteresisMinutes, incidents.AlertCooldownMinutes
            },
            healthThresholds = new
            {
                monitoring.HealthThresholds.DegradedLatencyMs,
                monitoring.HealthThresholds.DegradedPacketLossPercent,
                monitoring.HealthThresholds.DegradedNetworkUtilizationPercent,
                monitoring.HealthThresholds.DegradedRsrpDbm,
                monitoring.HealthThresholds.DegradedAvailabilityPercent,
                monitoring.HealthThresholds.OfflineAvailabilityPercent,
                monitoring.HealthThresholds.OfflinePacketLossPercent
            },
            riskThresholds = new[]
            {
                new { metric = "Latency", unit = "ms", medium = incidents.MediumLatencyMs, high = incidents.HighLatencyMs, critical = incidents.CriticalLatencyMs },
                new { metric = "Packet loss", unit = "%", medium = incidents.MediumPacketLossPercent, high = incidents.HighPacketLossPercent, critical = incidents.CriticalPacketLossPercent },
                new { metric = "Utilization", unit = "%", medium = incidents.MediumUtilizationPercent, high = incidents.HighUtilizationPercent, critical = incidents.CriticalUtilizationPercent },
                new { metric = "Availability", unit = "%", medium = incidents.MediumAvailabilityPercent, high = incidents.HighAvailabilityPercent, critical = incidents.CriticalAvailabilityPercent }
            }
        });
    }
}
