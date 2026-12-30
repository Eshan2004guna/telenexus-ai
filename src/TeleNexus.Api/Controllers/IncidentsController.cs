using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Incidents;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/incidents")]
[Authorize(Policy = AuthorizationPolicyNames.IncidentsRead)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class IncidentsController :
    ControllerBase
{
    private readonly IIncidentManagementService
        _incidentService;

    private readonly IHostEnvironment _environment;

    private readonly IncidentManagementOptions _options;

    public IncidentsController(
        IIncidentManagementService incidentService,
        IHostEnvironment environment,
        IncidentManagementOptions options)
    {
        _incidentService = incidentService;
        _environment = environment;
        _options = options;
    }

    [HttpGet]
    public async Task<ActionResult<IncidentPage>>
        GetIncidents(
            [FromQuery] IncidentQuery query,
            CancellationToken cancellationToken)
    {
        return Ok(
            await _incidentService.GetIncidentsAsync(
                query,
                cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<
        ActionResult<IncidentDetailDto>>
        GetIncident(
            Guid id,
            CancellationToken cancellationToken)
    {
        var incident =
            await _incidentService.GetIncidentAsync(
                id,
                cancellationToken);

        if (incident is null)
        {
            return NotFound(new
            {
                message = "Incident not found."
            });
        }

        return Ok(incident);
    }

    [HttpPost]
    [Authorize(
        Policy =
            AuthorizationPolicyNames.IncidentsWrite)]
    public async Task<ActionResult<IncidentDto>>
        CreateIncident(
            [FromBody] CreateIncidentRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var incident =
                await _incidentService
                    .CreateIncidentAsync(
                        request,
                        actor,
                        cancellationToken);

            return CreatedAtAction(
                nameof(GetIncident),
                new
                {
                    id = incident.Id
                },
                incident);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPost("{id:guid}/acknowledge")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames.IncidentsWrite)]
    public async Task<ActionResult<IncidentDto>>
        AcknowledgeIncident(
            Guid id,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var incident =
                await _incidentService
                    .AcknowledgeIncidentAsync(
                        id,
                        actor,
                        cancellationToken);

            return Ok(incident);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPut("{id:guid}/status")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames.IncidentsWrite)]
    public async Task<ActionResult<IncidentDto>>
        TransitionIncident(
            Guid id,
            [FromBody] TransitionIncidentRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var incident =
                await _incidentService
                    .TransitionIncidentAsync(
                        id,
                        request,
                        actor,
                        cancellationToken);

            return Ok(incident);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPost("generate")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .IncidentManagementControl)]
    public async Task<IActionResult> Generate(
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment() &&
            !_options.AllowProductionControl)
        {
            return Conflict(new
            {
                message =
                    "Incident generation control is disabled in this environment."
            });
        }

        try
        {
            var generated =
                await _incidentService
                    .GenerateFromTelemetryAsync(
                        cancellationToken);

            return Ok(new
            {
                generatedIncidentCount =
                    generated
            });
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpGet("dashboard")]
    public async Task<
        ActionResult<IncidentDashboardSummaryDto>>
        GetDashboard(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _incidentService
                .GetIncidentDashboardAsync(
                    cancellationToken));
    }

    private bool TryGetActor(
        out IncidentManagementActor actor)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var actorId))
        {
            actor = null!;

            return false;
        }

        var roles = User.FindAll("role")
            .Select(claim => claim.Value)
            .ToArray();

        actor = new IncidentManagementActor(
            actorId,
            roles);

        return true;
    }

    private ActionResult HandleError(
        IncidentManagementException exception)
    {
        var body = new
        {
            message = exception.Message
        };

        return exception.Kind switch
        {
            IncidentManagementErrorKind.NotFound =>
                NotFound(body),

            IncidentManagementErrorKind.Conflict =>
                Conflict(body),

            IncidentManagementErrorKind.Forbidden =>
                Forbid(),

            _ => BadRequest(body)
        };
    }
}
