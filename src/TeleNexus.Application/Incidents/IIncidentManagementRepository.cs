using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Incidents;

public interface IIncidentManagementRepository
{
    Task<IncidentPage> GetIncidentsAsync(
        IncidentQuery query,
        CancellationToken cancellationToken = default);

    Task<IncidentDetailDto?> GetIncidentAsync(
        Guid incidentId,
        CancellationToken cancellationToken = default);

    Task<IncidentDto> CreateIncidentAsync(
        CreateIncidentRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<IncidentDto> AcknowledgeIncidentAsync(
        Guid incidentId,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<IncidentDto> TransitionIncidentAsync(
        Guid incidentId,
        TransitionIncidentRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<int> GenerateFromTelemetryAsync(
        IReadOnlyList<TowerTelemetryDto> telemetry,
        IncidentManagementOptions options,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignableEngineerDto>> GetAssignableEngineersAsync(
        CancellationToken cancellationToken = default);

    Task<WorkOrderPage> GetWorkOrdersAsync(
        WorkOrderQuery query,
        CancellationToken cancellationToken = default);

    Task<WorkOrderDetailDto?> GetWorkOrderAsync(
        Guid workOrderId,
        CancellationToken cancellationToken = default);

    Task<WorkOrderDto> CreateWorkOrderAsync(
        CreateWorkOrderRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<WorkOrderDto> AssignWorkOrderAsync(
        Guid workOrderId,
        AssignWorkOrderRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<WorkOrderDto> TransitionWorkOrderAsync(
        Guid workOrderId,
        TransitionWorkOrderRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<WorkOrderNoteDto> AddWorkOrderNoteAsync(
        Guid workOrderId,
        CreateWorkOrderNoteRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default);

    Task<IncidentDashboardSummaryDto>
        GetIncidentDashboardAsync(
            CancellationToken cancellationToken = default);

    Task<WorkOrderDashboardSummaryDto>
        GetWorkOrderDashboardAsync(
            CancellationToken cancellationToken = default);
}
