using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.Incidents;

public sealed record IncidentManagementActor(
    Guid Id,
    IReadOnlyList<string> Roles
);

public sealed class CreateIncidentRequest
{
    [Required]
    public Guid TowerId { get; set; }

    [Required]
    [StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 3)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string Severity { get; set; } = "Low";
}

public sealed class TransitionIncidentRequest
{
    [Required]
    [StringLength(20)]
    public string Status { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Note { get; set; }
}

public sealed class CreateWorkOrderRequest
{
    [Required]
    public Guid IncidentId { get; set; }

    [Required]
    [StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 3)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string Priority { get; set; } = "Medium";

    public Guid? AssignedEngineerId { get; set; }

    public DateTime? DueAtUtc { get; set; }
}

public sealed class AssignWorkOrderRequest
{
    [Required]
    public Guid AssignedEngineerId { get; set; }

    [StringLength(1000)]
    public string? Note { get; set; }
}

public sealed class TransitionWorkOrderRequest
{
    [Required]
    [StringLength(20)]
    public string Status { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Note { get; set; }
}

public sealed class CreateWorkOrderNoteRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Note { get; set; } = string.Empty;
}

public sealed class IncidentQuery
{
    [StringLength(150)]
    public string? Search { get; set; }

    [StringLength(20)]
    public string? Severity { get; set; }

    [StringLength(20)]
    public string? Status { get; set; }

    public Guid? TowerId { get; set; }

    public bool? IsSimulated { get; set; }

    [Range(1, 10000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public sealed class WorkOrderQuery
{
    [StringLength(150)]
    public string? Search { get; set; }

    [StringLength(20)]
    public string? Status { get; set; }

    [StringLength(20)]
    public string? Priority { get; set; }

    public Guid? IncidentId { get; set; }

    public Guid? AssignedEngineerId { get; set; }

    [Range(1, 10000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public sealed record IncidentStatusHistoryDto(
    Guid Id,
    string? FromStatus,
    string ToStatus,
    Guid ChangedByUserId,
    DateTime ChangedAtUtc,
    string? Note
);

public sealed record IncidentDto(
    Guid Id,
    Guid TowerId,
    string TowerCode,
    string TowerName,
    string Region,
    string Title,
    string Description,
    string Severity,
    string Status,
    string Source,
    bool IsSimulated,
    DateTime OpenedAtUtc,
    DateTime? AcknowledgedAtUtc,
    DateTime? InvestigatingAtUtc,
    DateTime? ResolvedAtUtc,
    DateTime? ClosedAtUtc,
    DateTime? LastTelemetryAtUtc,
    decimal? MttrMinutes,
    DateTime UpdatedAtUtc
);

public sealed record IncidentDetailDto(
    IncidentDto Incident,
    IReadOnlyList<IncidentStatusHistoryDto> StatusHistory,
    IReadOnlyList<WorkOrderDto> WorkOrders
);

public sealed record IncidentPage(
    IReadOnlyList<IncidentDto> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)PageSize);
}

// Minimal assignment directory: no account or security metadata.
public sealed record AssignableEngineerDto(
    Guid Id,
    string DisplayName
);

public sealed record WorkOrderStatusHistoryDto(
    Guid Id,
    string? FromStatus,
    string ToStatus,
    Guid ChangedByUserId,
    DateTime ChangedAtUtc,
    string? Note
);

public sealed record WorkOrderNoteDto(
    Guid Id,
    Guid AuthorUserId,
    string AuthorDisplayName,
    string Note,
    DateTime CreatedAtUtc
);

public sealed record WorkOrderDto(
    Guid Id,
    Guid IncidentId,
    Guid TowerId,
    string TowerCode,
    string TowerName,
    string Title,
    string Description,
    string Priority,
    string Status,
    Guid? AssignedEngineerId,
    string? AssignedEngineerName,
    DateTime? DueAtUtc,
    DateTime CreatedAtUtc,
    DateTime? AssignedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    DateTime? ClosedAtUtc,
    DateTime UpdatedAtUtc
);

public sealed record WorkOrderDetailDto(
    WorkOrderDto WorkOrder,
    IReadOnlyList<WorkOrderStatusHistoryDto>
        StatusHistory,
    IReadOnlyList<WorkOrderNoteDto> Notes
);

public sealed record WorkOrderPage(
    IReadOnlyList<WorkOrderDto> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)PageSize);
}

public sealed record IncidentDashboardSummaryDto(
    int ActiveIncidentCount,
    int CriticalIncidentCount,
    int HighIncidentCount,
    int PendingWorkOrderCount,
    decimal AverageMttrMinutes,
    DateTime? LastGeneratedAtUtc,
    bool IsSimulated
);

public sealed record WorkOrderDashboardSummaryDto(
    int OpenCount,
    int AssignedCount,
    int InProgressCount,
    int CompletedCount,
    int OverdueCount,
    bool IsSimulated
);
