using TeleNexus.Application.Auth;
using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Incidents;

public sealed class IncidentManagementService :
    IIncidentManagementService
{
    private static readonly SemaphoreSlim
        GenerationLock = new(1, 1);

    private readonly IIncidentManagementRepository
        _repository;

    private readonly INetworkMonitoringRepository
        _monitoringRepository;

    private readonly IncidentManagementOptions _options;

    public IncidentManagementService(
        IIncidentManagementRepository repository,
        INetworkMonitoringRepository monitoringRepository,
        IncidentManagementOptions options)
    {
        _repository = repository;
        _monitoringRepository =
            monitoringRepository;
        _options = options;
    }

    public Task<IncidentPage> GetIncidentsAsync(
        IncidentQuery query,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetIncidentsAsync(
            query,
            cancellationToken);
    }

    public Task<IncidentDetailDto?> GetIncidentAsync(
        Guid incidentId,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetIncidentAsync(
            incidentId,
            cancellationToken);
    }

    public async Task<IncidentDto> CreateIncidentAsync(
        CreateIncidentRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        EnsureIncidentMutationRole(actor);

        if (!IncidentSeverities.IsValid(
                request.Severity))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The incident severity is invalid.");
        }

        return await _repository.CreateIncidentAsync(
            request,
            actor,
            cancellationToken);
    }

    public async Task<IncidentDto>
        AcknowledgeIncidentAsync(
            Guid incidentId,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureIncidentMutationRole(actor);

        return await _repository
            .AcknowledgeIncidentAsync(
                incidentId,
                actor,
                cancellationToken);
    }

    public async Task<IncidentDto>
        TransitionIncidentAsync(
            Guid incidentId,
            TransitionIncidentRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureIncidentMutationRole(actor);

        if (!IncidentStatuses.IsValid(
                request.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The incident status is invalid.");
        }

        var incident =
            await _repository.GetIncidentAsync(
                incidentId,
                cancellationToken);

        if (incident is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Incident not found.");
        }

        if (!IncidentStatuses.CanTransition(
                incident.Incident.Status,
                request.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                $"Incident status cannot transition from " +
                $"{incident.Incident.Status} to " +
                $"{request.Status}.");
        }

        return await _repository
            .TransitionIncidentAsync(
                incidentId,
                request,
                actor,
                cancellationToken);
    }

    public async Task<int> GenerateFromTelemetryAsync(
        CancellationToken cancellationToken = default)
    {
        await GenerationLock.WaitAsync(
            cancellationToken);

        try
        {
            var current =
                await _monitoringRepository
                    .GetCurrentMetricsAsync(
                        cancellationToken);

            return await _repository
                .GenerateFromTelemetryAsync(
                    current.Towers,
                    _options,
                    cancellationToken);
        }
        finally
        {
            GenerationLock.Release();
        }
    }

    public Task<IReadOnlyList<AssignableEngineerDto>> GetAssignableEngineersAsync(
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        EnsureWorkOrderManageRole(actor);
        return _repository.GetAssignableEngineersAsync(cancellationToken);
    }

    public Task<WorkOrderPage> GetWorkOrdersAsync(
        WorkOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetWorkOrdersAsync(
            query,
            cancellationToken);
    }

    public Task<WorkOrderDetailDto?> GetWorkOrderAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetWorkOrderAsync(
            workOrderId,
            cancellationToken);
    }

    public async Task<WorkOrderDto>
        CreateWorkOrderAsync(
            CreateWorkOrderRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureWorkOrderManageRole(actor);

        if (!WorkOrderPriorities.IsValid(
                request.Priority))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The work-order priority is invalid.");
        }

        if (request.DueAtUtc.HasValue &&
            request.DueAtUtc.Value <=
                DateTime.UtcNow)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The work-order due date must be in the future.");
        }

        return await _repository.CreateWorkOrderAsync(
            request,
            actor,
            cancellationToken);
    }

    public async Task<WorkOrderDto>
        AssignWorkOrderAsync(
            Guid workOrderId,
            AssignWorkOrderRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureWorkOrderManageRole(actor);

        return await _repository.AssignWorkOrderAsync(
            workOrderId,
            request,
            actor,
            cancellationToken);
    }

    public async Task<WorkOrderDto>
        TransitionWorkOrderAsync(
            Guid workOrderId,
            TransitionWorkOrderRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureWorkOrderUpdateRole(actor);

        if (!WorkOrderStatuses.IsValid(
                request.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The work-order status is invalid.");
        }

        return await _repository
            .TransitionWorkOrderAsync(
                workOrderId,
                request,
                actor,
                cancellationToken);
    }

    public async Task<WorkOrderNoteDto>
        AddWorkOrderNoteAsync(
            Guid workOrderId,
            CreateWorkOrderNoteRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        EnsureWorkOrderUpdateRole(actor);

        return await _repository
            .AddWorkOrderNoteAsync(
                workOrderId,
                request,
                actor,
                cancellationToken);
    }

    public Task<IncidentDashboardSummaryDto>
        GetIncidentDashboardAsync(
            CancellationToken cancellationToken = default)
    {
        return _repository
            .GetIncidentDashboardAsync(
                cancellationToken);
    }

    public Task<WorkOrderDashboardSummaryDto>
        GetWorkOrderDashboardAsync(
            CancellationToken cancellationToken = default)
    {
        return _repository
            .GetWorkOrderDashboardAsync(
                cancellationToken);
    }

    private static void EnsureIncidentMutationRole(
        IncidentManagementActor actor)
    {
        if (!actor.Roles.Any(role =>
                role == RoleNames.SystemAdministrator ||
                role == RoleNames.NocOperator ||
                role == RoleNames.NetworkEngineer ||
                role == RoleNames.OperationsManager))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Forbidden,
                "You do not have permission to mutate incidents.");
        }
    }

    private static void EnsureWorkOrderManageRole(
        IncidentManagementActor actor)
    {
        if (!actor.Roles.Any(role =>
                role == RoleNames.SystemAdministrator ||
                role == RoleNames.NocOperator ||
                role == RoleNames.OperationsManager))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Forbidden,
                "You do not have permission to manage work orders.");
        }
    }

    private static void EnsureWorkOrderUpdateRole(
        IncidentManagementActor actor)
    {
        if (!actor.Roles.Any(role =>
                role == RoleNames.SystemAdministrator ||
                role == RoleNames.NocOperator ||
                role == RoleNames.NetworkEngineer ||
                role == RoleNames.OperationsManager))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Forbidden,
                "You do not have permission to update work orders.");
        }
    }
}
