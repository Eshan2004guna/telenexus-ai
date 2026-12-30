using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Incidents;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/work-orders")]
[Authorize(Policy = AuthorizationPolicyNames.WorkOrdersRead)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class WorkOrdersController :
    ControllerBase
{
    private readonly IIncidentManagementService
        _incidentService;

    public WorkOrdersController(
        IIncidentManagementService incidentService)
    {
        _incidentService = incidentService;
    }

    [HttpGet]
    public async Task<ActionResult<WorkOrderPage>>
        GetWorkOrders(
            [FromQuery] WorkOrderQuery query,
            CancellationToken cancellationToken)
    {
        return Ok(
            await _incidentService.GetWorkOrdersAsync(
                query,
                cancellationToken));
    }

    [HttpGet("engineers")]
    [Authorize(Policy = AuthorizationPolicyNames.WorkOrdersManage)]
    public async Task<ActionResult<IReadOnlyList<AssignableEngineerDto>>> GetAssignableEngineers(
        CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _incidentService.GetAssignableEngineersAsync(actor, cancellationToken));
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<
        ActionResult<WorkOrderDetailDto>>
        GetWorkOrder(
            Guid id,
            CancellationToken cancellationToken)
    {
        var workOrder =
            await _incidentService.GetWorkOrderAsync(
                id,
                cancellationToken);

        if (workOrder is null)
        {
            return NotFound(new
            {
                message = "Work order not found."
            });
        }

        return Ok(workOrder);
    }

    [HttpPost]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .WorkOrdersManage)]
    public async Task<ActionResult<WorkOrderDto>>
        CreateWorkOrder(
            [FromBody] CreateWorkOrderRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var workOrder =
                await _incidentService
                    .CreateWorkOrderAsync(
                        request,
                        actor,
                        cancellationToken);

            return CreatedAtAction(
                nameof(GetWorkOrder),
                new
                {
                    id = workOrder.Id
                },
                workOrder);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPut("{id:guid}/assignment")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .WorkOrdersManage)]
    public async Task<ActionResult<WorkOrderDto>>
        AssignWorkOrder(
            Guid id,
            [FromBody] AssignWorkOrderRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var workOrder =
                await _incidentService
                    .AssignWorkOrderAsync(
                        id,
                        request,
                        actor,
                        cancellationToken);

            return Ok(workOrder);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPut("{id:guid}/status")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .WorkOrdersUpdate)]
    public async Task<ActionResult<WorkOrderDto>>
        TransitionWorkOrder(
            Guid id,
            [FromBody] TransitionWorkOrderRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var workOrder =
                await _incidentService
                    .TransitionWorkOrderAsync(
                        id,
                        request,
                        actor,
                        cancellationToken);

            return Ok(workOrder);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPost("{id:guid}/notes")]
    [Authorize(
        Policy =
            AuthorizationPolicyNames
                .WorkOrdersUpdate)]
    public async Task<ActionResult<WorkOrderNoteDto>>
        AddNote(
            Guid id,
            [FromBody] CreateWorkOrderNoteRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var note =
                await _incidentService
                    .AddWorkOrderNoteAsync(
                        id,
                        request,
                        actor,
                        cancellationToken);

            return Created(
                $"/api/work-orders/{id}",
                note);
        }
        catch (IncidentManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpGet("dashboard")]
    public async Task<
        ActionResult<WorkOrderDashboardSummaryDto>>
        GetDashboard(
            CancellationToken cancellationToken)
    {
        return Ok(
            await _incidentService
                .GetWorkOrderDashboardAsync(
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
