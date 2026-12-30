using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Infrastructure.Incidents;

public sealed class IncidentManagementRepository :
    IIncidentManagementRepository
{
    private readonly TeleNexusDbContext _dbContext;

    private readonly UserManager<ApplicationUser>
        _userManager;

    public IncidentManagementRepository(
        TeleNexusDbContext dbContext,
        UserManager<ApplicationUser> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    public async Task<IncidentPage> GetIncidentsAsync(
        IncidentQuery query,
        CancellationToken cancellationToken = default)
    {
        var incidents = _dbContext.Incidents
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(
                query.Search))
        {
            var search = query.Search
                .Trim()
                .ToLowerInvariant();

            incidents = incidents.Where(incident =>
                incident.Title
                    .ToLower()
                    .Contains(search) ||
                incident.Description
                    .ToLower()
                    .Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(
                query.Severity))
        {
            incidents = incidents.Where(incident =>
                incident.Severity ==
                query.Severity);
        }

        if (!string.IsNullOrWhiteSpace(
                query.Status))
        {
            incidents = incidents.Where(incident =>
                incident.Status ==
                query.Status);
        }

        if (query.TowerId.HasValue)
        {
            incidents = incidents.Where(incident =>
                incident.TowerId ==
                query.TowerId.Value);
        }

        if (query.IsSimulated.HasValue)
        {
            incidents = incidents.Where(incident =>
                incident.IsSimulated ==
                query.IsSimulated.Value);
        }

        var totalCount = await incidents.CountAsync(
            cancellationToken);

        var rows = await SelectIncidentRows(
                incidents
                    .OrderByDescending(incident =>
                        incident.OpenedAtUtc)
                    .ThenBy(incident => incident.Id)
                    .Skip(
                        (query.Page - 1) *
                        query.PageSize)
                    .Take(query.PageSize))
            .ToListAsync(cancellationToken);

        return new IncidentPage(
            rows.Select(MapIncident).ToArray(),
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<IncidentDetailDto?>
        GetIncidentAsync(
            Guid incidentId,
            CancellationToken cancellationToken = default)
    {
        var row = await SelectIncidentRows(
                _dbContext.Incidents
                    .AsNoTracking()
                    .Where(incident =>
                        incident.Id == incidentId))
            .SingleOrDefaultAsync(
                cancellationToken);

        if (row is null)
        {
            return null;
        }

        var histories = await _dbContext
            .IncidentStatusHistories
            .AsNoTracking()
            .Where(history =>
                history.IncidentId == incidentId)
            .OrderBy(history =>
                history.ChangedAtUtc)
            .Select(history =>
                new IncidentStatusHistoryDto(
                    history.Id,
                    history.FromStatus,
                    history.ToStatus,
                    history.ChangedByUserId,
                    history.ChangedAtUtc,
                    history.Note))
            .ToListAsync(cancellationToken);

        var workOrders =
            await GetWorkOrderDtosByIncidentAsync(
                incidentId,
                cancellationToken);

        return new IncidentDetailDto(
            MapIncident(row),
            histories,
            workOrders);
    }

    public async Task<IncidentDto> CreateIncidentAsync(
        CreateIncidentRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        await AcquireIncidentGenerationLockAsync(
            request.TowerId,
            cancellationToken);

        var towerExists = await _dbContext.CellTowers
            .AsNoTracking()
            .AnyAsync(
                tower =>
                    tower.Id == request.TowerId,
                cancellationToken);

        if (!towerExists)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Tower not found.");
        }

        var openIncidentExists =
            await _dbContext.Incidents
                .AsNoTracking()
                .AnyAsync(
                    incident =>
                        incident.TowerId ==
                            request.TowerId &&
                        incident.Status !=
                            IncidentStatuses.Resolved &&
                        incident.Status !=
                            IncidentStatuses.Closed,
                    cancellationToken);

        if (openIncidentExists)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "An open incident already exists for this tower.");
        }

        var now = DateTime.UtcNow;

        var incident = new Incident
        {
            Id = Guid.NewGuid(),
            TowerId = request.TowerId,
            Title = request.Title.Trim(),
            Description =
                request.Description.Trim(),
            Severity = request.Severity,
            Status = IncidentStatuses.Open,
            Source = "Manual",
            IsSimulated = false,
            OpenedAtUtc = now,
            AcknowledgedAtUtc = null,
            InvestigatingAtUtc = null,
            ResolvedAtUtc = null,
            ClosedAtUtc = null,
            RecoveryStartedAtUtc = null,
            LastTelemetryAtUtc = null,
            CreatedByUserId = actor.Id,
            UpdatedAtUtc = now,
            Version = Guid.NewGuid()
        };

        _dbContext.Incidents.Add(incident);

        _dbContext.IncidentStatusHistories.Add(
            new IncidentStatusHistory
            {
                Id = Guid.NewGuid(),
                IncidentId = incident.Id,
                FromStatus = null,
                ToStatus = IncidentStatuses.Open,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note = "Incident created"
            });

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await RecordAuditAsync(
                actor.Id,
                "IncidentCreated",
                incident.Id,
                JsonSerializer.Serialize(new
                {
                    incident.TowerId,
                    incident.Severity,
                    incident.IsSimulated
                }),
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "The incident changed concurrently.");
        }
        catch (DbUpdateException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "An open incident already exists for this tower.");
        }

        return await GetIncidentDtoAsync(
            incident.Id,
            cancellationToken);
    }

    public async Task<IncidentDto>
        AcknowledgeIncidentAsync(
            Guid incidentId,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var incident =
            await FindIncidentAsync(
                incidentId,
                cancellationToken);

        if (incident.Status !=
            IncidentStatuses.Open)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "Only open incidents can be acknowledged.");
        }

        var now = DateTime.UtcNow;

        incident.Status =
            IncidentStatuses.Acknowledged;

        incident.AcknowledgedAtUtc = now;

        incident.AcknowledgedByUserId =
            actor.Id;

        incident.UpdatedAtUtc = now;

        incident.Version = Guid.NewGuid();

        _dbContext.IncidentStatusHistories.Add(
            new IncidentStatusHistory
            {
                Id = Guid.NewGuid(),
                IncidentId = incident.Id,
                FromStatus = IncidentStatuses.Open,
                ToStatus =
                    IncidentStatuses.Acknowledged,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note = "Incident acknowledged"
            });

        await SaveAndAuditIncidentAsync(
            incident,
            actor.Id,
            "IncidentAcknowledged",
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return await GetIncidentDtoAsync(
            incident.Id,
            cancellationToken);
    }

    public async Task<IncidentDto>
        TransitionIncidentAsync(
            Guid incidentId,
            TransitionIncidentRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var incident =
            await FindIncidentAsync(
                incidentId,
                cancellationToken);

        if (!IncidentStatuses.CanTransition(
                incident.Status,
                request.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                $"Incident status cannot transition " +
                $"from {incident.Status} " +
                $"to {request.Status}.");
        }

        var previousStatus =
            incident.Status;

        var now = DateTime.UtcNow;

        incident.Status = request.Status;

        incident.UpdatedAtUtc = now;

        incident.Version = Guid.NewGuid();

        switch (request.Status)
        {
            case IncidentStatuses.Investigating:
                incident.InvestigatingAtUtc = now;
                break;

            case IncidentStatuses.Resolved:
                incident.ResolvedAtUtc = now;
                incident.ResolvedByUserId = actor.Id;
                break;

            case IncidentStatuses.Closed:
                incident.ClosedAtUtc = now;
                incident.ClosedByUserId = actor.Id;
                break;
        }

        _dbContext.IncidentStatusHistories.Add(
            new IncidentStatusHistory
            {
                Id = Guid.NewGuid(),
                IncidentId = incident.Id,
                FromStatus = previousStatus,
                ToStatus = request.Status,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note = request.Note
            });

        await SaveAndAuditIncidentAsync(
            incident,
            actor.Id,
            "IncidentStatusChanged",
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return await GetIncidentDtoAsync(
            incident.Id,
            cancellationToken);
    }

    public async Task<int> GenerateFromTelemetryAsync(
        IReadOnlyList<TowerTelemetryDto> telemetry,
        IncidentManagementOptions options,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var createdCount = 0;

        // Acquire per-tower locks in a stable order across concurrent runs.
        foreach (var sample in telemetry.OrderBy(item => item.TowerId))
        {
            if (!sample.IsSimulated)
            {
                continue;
            }

            await AcquireIncidentGenerationLockAsync(
                sample.TowerId,
                cancellationToken);

            var incident = await _dbContext.Incidents
                .AsTracking()
                .Where(item =>
                    item.TowerId == sample.TowerId &&
                    item.Status !=
                        IncidentStatuses.Resolved &&
                    item.Status !=
                        IncidentStatuses.Closed)
                .OrderByDescending(item =>
                    item.OpenedAtUtc)
                .FirstOrDefaultAsync(
                    cancellationToken);

            var severity =
                IncidentSeverityEvaluator.Evaluate(
                    sample,
                    options);

            if (incident is null)
            {
                if (severity is null)
                {
                    continue;
                }

                var cooldownCutoff =
                    sample.TimestampUtc.AddMinutes(
                        -options
                            .AlertCooldownMinutes);

                var recentlyResolved =
                    await _dbContext.Incidents
                        .AsNoTracking()
                        .Where(item =>
                            item.TowerId ==
                                sample.TowerId &&
                            item.IsSimulated &&
                            (item.Status == IncidentStatuses.Resolved ||
                             item.Status == IncidentStatuses.Closed) &&
                            item.ResolvedAtUtc >= cooldownCutoff)
                        .AnyAsync(cancellationToken);

                if (recentlyResolved)
                {
                    continue;
                }

                incident = new Incident
                {
                    Id = Guid.NewGuid(),
                    TowerId = sample.TowerId,
                    Title =
                        $"Simulated {severity} incident",
                    Description =
                        $"Synthetic abnormal telemetry on " +
                        $"{sample.TowerName}: " +
                        $"latency {sample.LatencyMs:F2} ms, " +
                        $"packet loss " +
                        $"{sample.PacketLossPercent:F2}%, " +
                        $"utilization " +
                        $"{sample.NetworkUtilizationPercent:F2}%, " +
                        $"availability " +
                        $"{sample.AvailabilityPercent:F2}%.",
                    Severity = severity,
                    Status = IncidentStatuses.Open,
                    Source = "Telemetry",
                    IsSimulated = true,
                    OpenedAtUtc =
                        sample.TimestampUtc,
                    LastTelemetryAtUtc =
                        sample.TimestampUtc,
                    CreatedByUserId = Guid.Empty,
                    UpdatedAtUtc =
                        sample.TimestampUtc,
                    Version = Guid.NewGuid()
                };

                _dbContext.Incidents.Add(incident);

                _dbContext.IncidentStatusHistories.Add(
                    new IncidentStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        IncidentId = incident.Id,
                        FromStatus = null,
                        ToStatus =
                            IncidentStatuses.Open,
                        ChangedByUserId = Guid.Empty,
                        ChangedAtUtc =
                            sample.TimestampUtc,
                        Note =
                            "Generated from simulated telemetry"
                    });

                await RecordAuditAsync(
                    Guid.Empty,
                    "IncidentGenerated",
                    incident.Id,
                    JsonSerializer.Serialize(new
                    {
                        incident.TowerId,
                        incident.Severity,
                        incident.IsSimulated
                    }),
                    cancellationToken);

                createdCount++;

                continue;
            }

            // A simulated sample must never alter an operator-created incident.
            // Ignore repeated or out-of-order samples as well.
            if (!incident.IsSimulated || incident.Source != "Telemetry" ||
                (incident.LastTelemetryAtUtc.HasValue &&
                 sample.TimestampUtc <= incident.LastTelemetryAtUtc.Value))
            {
                continue;
            }

            incident.LastTelemetryAtUtc = sample.TimestampUtc;

            if (severity is null)
            {
                if (!incident.RecoveryStartedAtUtc
                        .HasValue)
                {
                    incident.RecoveryStartedAtUtc =
                        sample.TimestampUtc;
                }

                var recoveryElapsed =
                    sample.TimestampUtc -
                    incident.RecoveryStartedAtUtc
                        .Value;

                if (recoveryElapsed.TotalMinutes >=
                    options
                        .RecoveryHysteresisMinutes)
                {
                    await ResolveIncidentFromTelemetryAsync(
                        incident,
                        sample.TimestampUtc,
                        cancellationToken);
                }
            }
            else
            {
                incident.RecoveryStartedAtUtc = null;

                if (IncidentSeverities.Rank(
                        severity) >
                    IncidentSeverities.Rank(
                        incident.Severity))
                {
                    incident.Severity = severity;
                }
            }

            incident.UpdatedAtUtc =
                sample.TimestampUtc;

            incident.Version = Guid.NewGuid();
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return createdCount;
    }

    public async Task<IReadOnlyList<AssignableEngineerDto>> GetAssignableEngineersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users.AsNoTracking()
            .Where(user => user.IsActive && _dbContext.UserRoles.Any(userRole =>
                userRole.UserId == user.Id && _dbContext.Roles.Any(role =>
                    role.Id == userRole.RoleId && role.Name == RoleNames.NetworkEngineer)))
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .Select(user => new AssignableEngineerDto(user.Id, user.DisplayName))
            .ToListAsync(cancellationToken);
    }

    public async Task<WorkOrderPage> GetWorkOrdersAsync(
        WorkOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        var workOrders = _dbContext.WorkOrders
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(
                query.Search))
        {
            var search = query.Search
                .Trim()
                .ToLowerInvariant();

            workOrders = workOrders.Where(workOrder =>
                workOrder.Title
                    .ToLower()
                    .Contains(search) ||
                workOrder.Description
                    .ToLower()
                    .Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(
                query.Status))
        {
            workOrders = workOrders.Where(workOrder =>
                workOrder.Status ==
                query.Status);
        }

        if (!string.IsNullOrWhiteSpace(
                query.Priority))
        {
            workOrders = workOrders.Where(workOrder =>
                workOrder.Priority ==
                query.Priority);
        }

        if (query.IncidentId.HasValue)
        {
            workOrders = workOrders.Where(workOrder =>
                workOrder.IncidentId ==
                query.IncidentId.Value);
        }

        if (query.AssignedEngineerId.HasValue)
        {
            workOrders = workOrders.Where(workOrder =>
                workOrder.AssignedEngineerId ==
                query.AssignedEngineerId.Value);
        }

        var totalCount = await workOrders.CountAsync(
            cancellationToken);

        var rows = await SelectWorkOrderRows(
                workOrders
                    .OrderByDescending(workOrder =>
                        workOrder.CreatedAtUtc)
                    .ThenBy(workOrder =>
                        workOrder.Id)
                    .Skip(
                        (query.Page - 1) *
                        query.PageSize)
                    .Take(query.PageSize))
            .ToListAsync(cancellationToken);

        return new WorkOrderPage(
            rows.Select(MapWorkOrder).ToArray(),
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<WorkOrderDetailDto?>
        GetWorkOrderAsync(
            Guid workOrderId,
            CancellationToken cancellationToken = default)
    {
        var row = await SelectWorkOrderRows(
                _dbContext.WorkOrders
                    .AsNoTracking()
                    .Where(workOrder =>
                        workOrder.Id ==
                        workOrderId))
            .SingleOrDefaultAsync(
                cancellationToken);

        if (row is null)
        {
            return null;
        }

        var histories = await _dbContext
            .WorkOrderStatusHistories
            .AsNoTracking()
            .Where(history =>
                history.WorkOrderId ==
                workOrderId)
            .OrderBy(history =>
                history.ChangedAtUtc)
            .Select(history =>
                new WorkOrderStatusHistoryDto(
                    history.Id,
                    history.FromStatus,
                    history.ToStatus,
                    history.ChangedByUserId,
                    history.ChangedAtUtc,
                    history.Note))
            .ToListAsync(cancellationToken);

        var notes = await (
            from note in _dbContext.WorkOrderNotes
                .AsNoTracking()

            join author in _dbContext.Users
                .AsNoTracking()

            on note.AuthorUserId equals
                author.Id

            where note.WorkOrderId ==
                workOrderId

            orderby note.CreatedAtUtc

            select new WorkOrderNoteDto(
                note.Id,
                note.AuthorUserId,
                author.DisplayName,
                note.Note,
                note.CreatedAtUtc)
        ).ToListAsync(cancellationToken);

        return new WorkOrderDetailDto(
            MapWorkOrder(row),
            histories,
            notes);
    }

    public async Task<WorkOrderDto> CreateWorkOrderAsync(
        CreateWorkOrderRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var incident = await _dbContext.Incidents
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item =>
                    item.Id ==
                    request.IncidentId,
                cancellationToken);

        if (incident is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Incident not found.");
        }

        if (request.AssignedEngineerId.HasValue)
        {
            await ValidateEngineerAsync(
                request.AssignedEngineerId.Value,
                cancellationToken);
        }

        var now = DateTime.UtcNow;

        var workOrder = new WorkOrder
        {
            Id = Guid.NewGuid(),
            IncidentId = request.IncidentId,
            TowerId = incident.TowerId,
            Title = request.Title.Trim(),
            Description =
                request.Description.Trim(),
            Priority = request.Priority,
            Status =
                request.AssignedEngineerId.HasValue
                    ? WorkOrderStatuses.Assigned
                    : WorkOrderStatuses.Open,
            AssignedEngineerId =
                request.AssignedEngineerId,
            DueAtUtc = request.DueAtUtc,
            CreatedByUserId = actor.Id,
            CreatedAtUtc = now,
            AssignedAtUtc =
                request.AssignedEngineerId.HasValue
                    ? now
                    : null,
            UpdatedAtUtc = now,
            Version = Guid.NewGuid()
        };

        _dbContext.WorkOrders.Add(workOrder);

        _dbContext.WorkOrderStatusHistories.Add(
            new WorkOrderStatusHistory
            {
                Id = Guid.NewGuid(),
                WorkOrderId = workOrder.Id,
                FromStatus = null,
                ToStatus = workOrder.Status,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note =
                    request.AssignedEngineerId.HasValue
                        ? "Work order created and assigned"
                        : "Work order created"
            });

        await SaveAndAuditWorkOrderAsync(
            workOrder,
            actor.Id,
            "WorkOrderCreated",
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return await GetWorkOrderDtoAsync(
            workOrder.Id,
            cancellationToken);
    }

    public async Task<WorkOrderDto> AssignWorkOrderAsync(
        Guid workOrderId,
        AssignWorkOrderRequest request,
        IncidentManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var workOrder =
            await FindWorkOrderAsync(
                workOrderId,
                cancellationToken);

        await ValidateEngineerAsync(
            request.AssignedEngineerId,
            cancellationToken);

        if (workOrder.Status is
            WorkOrderStatuses.Completed or
            WorkOrderStatuses.Closed or
            WorkOrderStatuses.Cancelled)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "A terminal work order cannot be reassigned.");
        }

        var previousStatus =
            workOrder.Status;

        var now = DateTime.UtcNow;

        workOrder.AssignedEngineerId =
            request.AssignedEngineerId;

        workOrder.Status =
            WorkOrderStatuses.Assigned;

        workOrder.AssignedAtUtc = now;

        workOrder.UpdatedAtUtc = now;

        workOrder.Version = Guid.NewGuid();

        _dbContext.WorkOrderStatusHistories.Add(
            new WorkOrderStatusHistory
            {
                Id = Guid.NewGuid(),
                WorkOrderId = workOrder.Id,
                FromStatus = previousStatus,
                ToStatus =
                    WorkOrderStatuses.Assigned,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note = request.Note
            });

        await SaveAndAuditWorkOrderAsync(
            workOrder,
            actor.Id,
            "WorkOrderAssigned",
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return await GetWorkOrderDtoAsync(
            workOrder.Id,
            cancellationToken);
    }

    public async Task<WorkOrderDto>
        TransitionWorkOrderAsync(
            Guid workOrderId,
            TransitionWorkOrderRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var workOrder =
            await FindWorkOrderAsync(
                workOrderId,
                cancellationToken);
        EnsureAssignedEngineerAccess(actor, workOrder.AssignedEngineerId);

        if (!WorkOrderStatuses.CanTransition(
                workOrder.Status,
                request.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                $"Work-order status cannot transition " +
                $"from {workOrder.Status} " +
                $"to {request.Status}.");
        }

        if (request.Status ==
                WorkOrderStatuses.Assigned &&
            !workOrder.AssignedEngineerId.HasValue)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "An assigned engineer is required.");
        }

        var previousStatus =
            workOrder.Status;

        var now = DateTime.UtcNow;

        workOrder.Status = request.Status;

        workOrder.UpdatedAtUtc = now;

        workOrder.Version = Guid.NewGuid();

        switch (request.Status)
        {
            case WorkOrderStatuses.InProgress:
                workOrder.StartedAtUtc = now;
                break;

            case WorkOrderStatuses.Completed:
                workOrder.CompletedAtUtc = now;
                break;

            case WorkOrderStatuses.Closed:
                workOrder.ClosedAtUtc = now;
                break;
        }

        _dbContext.WorkOrderStatusHistories.Add(
            new WorkOrderStatusHistory
            {
                Id = Guid.NewGuid(),
                WorkOrderId = workOrder.Id,
                FromStatus = previousStatus,
                ToStatus = request.Status,
                ChangedByUserId = actor.Id,
                ChangedAtUtc = now,
                Note = request.Note
            });

        await SaveAndAuditWorkOrderAsync(
            workOrder,
            actor.Id,
            "WorkOrderStatusChanged",
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return await GetWorkOrderDtoAsync(
            workOrder.Id,
            cancellationToken);
    }

    public async Task<WorkOrderNoteDto>
        AddWorkOrderNoteAsync(
            Guid workOrderId,
            CreateWorkOrderNoteRequest request,
            IncidentManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database
                .BeginTransactionAsync(
                    cancellationToken);

        var workOrder =
            await FindWorkOrderAsync(
                workOrderId,
                cancellationToken);
        EnsureAssignedEngineerAccess(actor, workOrder.AssignedEngineerId);

        if (WorkOrderStatuses.IsTerminal(
                workOrder.Status))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "Notes cannot be added to a terminal work order.");
        }

        var note = new WorkOrderNote
        {
            Id = Guid.NewGuid(),
            WorkOrderId = workOrder.Id,
            AuthorUserId = actor.Id,
            Note = request.Note.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.WorkOrderNotes.Add(note);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        await RecordAuditAsync(
            actor.Id,
            "WorkOrderNoteAdded",
            workOrder.Id,
            JsonSerializer.Serialize(new
            {
                note = note.Note
            }),
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        var author = await _dbContext.Users
            .AsNoTracking()
            .Where(user =>
                user.Id == actor.Id)
            .Select(user =>
                user.DisplayName)
            .SingleAsync(cancellationToken);

        return new WorkOrderNoteDto(
            note.Id,
            note.AuthorUserId,
            author,
            note.Note,
            note.CreatedAtUtc);
    }

    public async Task<IncidentDashboardSummaryDto>
        GetIncidentDashboardAsync(
            CancellationToken cancellationToken = default)
    {
        var activeIncidents = await _dbContext.Incidents
            .AsNoTracking()
            .Where(incident =>
                incident.Status !=
                    IncidentStatuses.Resolved &&
                incident.Status !=
                    IncidentStatuses.Closed)
            .ToListAsync(cancellationToken);

        var pendingWorkOrders = await _dbContext
            .WorkOrders
            .AsNoTracking()
            .CountAsync(
                workOrder =>
                    workOrder.Status !=
                        WorkOrderStatuses.Completed &&
                    workOrder.Status !=
                        WorkOrderStatuses.Closed &&
                    workOrder.Status !=
                        WorkOrderStatuses.Cancelled,
                cancellationToken);

        var resolvedIncidents = await _dbContext
            .Incidents
            .AsNoTracking()
            .Where(incident =>
                incident.ResolvedAtUtc.HasValue)
            .Select(incident => new
            {
                incident.OpenedAtUtc,
                ResolvedAtUtc =
                    incident.ResolvedAtUtc!.Value
            })
            .ToListAsync(cancellationToken);

        var averageMttr =
            resolvedIncidents.Count == 0
                ? 0
                : resolvedIncidents.Average(item =>
                    (item.ResolvedAtUtc -
                        item.OpenedAtUtc)
                    .TotalMinutes);

        var lastGenerated = await _dbContext.Incidents
            .AsNoTracking()
            .Where(incident =>
                incident.Source == "Telemetry")
            .OrderByDescending(incident =>
                incident.OpenedAtUtc)
            .Select(incident =>
                (DateTime?)incident.OpenedAtUtc)
            .FirstOrDefaultAsync(
                cancellationToken);

        return new IncidentDashboardSummaryDto(
            activeIncidents.Count,
            activeIncidents.Count(incident =>
                incident.Severity ==
                IncidentSeverities.Critical),
            activeIncidents.Count(incident =>
                incident.Severity ==
                IncidentSeverities.High),
            pendingWorkOrders,
            Math.Round(
                (decimal)averageMttr,
                2),
            lastGenerated,
            true);
    }

    public async Task<WorkOrderDashboardSummaryDto>
        GetWorkOrderDashboardAsync(
            CancellationToken cancellationToken = default)
    {
        var workOrders = await _dbContext.WorkOrders
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        return new WorkOrderDashboardSummaryDto(
            workOrders.Count(item =>
                item.Status ==
                WorkOrderStatuses.Open),
            workOrders.Count(item =>
                item.Status ==
                WorkOrderStatuses.Assigned),
            workOrders.Count(item =>
                item.Status ==
                WorkOrderStatuses.InProgress),
            workOrders.Count(item =>
                item.Status ==
                WorkOrderStatuses.Completed),
            workOrders.Count(item =>
                item.DueAtUtc.HasValue &&
                item.DueAtUtc.Value < now &&
                item.Status !=
                    WorkOrderStatuses.Completed &&
                item.Status !=
                    WorkOrderStatuses.Closed &&
                item.Status !=
                    WorkOrderStatuses.Cancelled),
            true);
    }

    private async Task<IncidentDto>
        GetIncidentDtoAsync(
            Guid incidentId,
            CancellationToken cancellationToken)
    {
        var detail =
            await GetIncidentAsync(
                incidentId,
                cancellationToken);

        if (detail is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Incident not found.");
        }

        return detail.Incident;
    }

    private async Task<WorkOrderDto>
        GetWorkOrderDtoAsync(
            Guid workOrderId,
            CancellationToken cancellationToken)
    {
        var detail =
            await GetWorkOrderAsync(
                workOrderId,
                cancellationToken);

        if (detail is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Work order not found.");
        }

        return detail.WorkOrder;
    }

    private async Task<Incident> FindIncidentAsync(
        Guid incidentId,
        CancellationToken cancellationToken)
    {
        var incident =
            await _dbContext.Incidents
                .SingleOrDefaultAsync(
                    item =>
                        item.Id == incidentId,
                    cancellationToken);

        if (incident is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Incident not found.");
        }

        return incident;
    }

    private async Task<WorkOrder> FindWorkOrderAsync(
        Guid workOrderId,
        CancellationToken cancellationToken)
    {
        // All mutation callers hold a transaction. Lock the row before checking
        // assignment and status so a concurrent reassignment cannot bypass RBAC.
        IQueryable<WorkOrder> query = _dbContext.WorkOrders
            .Where(item => item.Id == workOrderId);
        if (_dbContext.Database.IsNpgsql())
        {
            query = _dbContext.WorkOrders.FromSqlInterpolated($"""
                SELECT * FROM work_orders WHERE "Id" = {workOrderId} FOR UPDATE
                """);
        }

        var workOrder = (await query.AsTracking().ToListAsync(cancellationToken))
            .SingleOrDefault();

        if (workOrder is null)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.NotFound,
                "Work order not found.");
        }

        return workOrder;
    }

    private static void EnsureAssignedEngineerAccess(
        IncidentManagementActor actor,
        Guid? assignedEngineerId)
    {
        if (actor.Roles.Any(role => role == RoleNames.SystemAdministrator ||
            role == RoleNames.NocOperator || role == RoleNames.OperationsManager))
        {
            return;
        }

        if (!actor.Roles.Contains(RoleNames.NetworkEngineer) ||
            assignedEngineerId != actor.Id)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Forbidden,
                "Only the assigned engineer can update this work order.");
        }
    }

    private async Task ValidateEngineerAsync(
        Guid engineerId,
        CancellationToken cancellationToken)
    {
        var engineer =
            await _userManager.FindByIdAsync(
                engineerId.ToString());

        if (engineer is null ||
            !engineer.IsActive ||
            !await _userManager.IsInRoleAsync(
                engineer,
                RoleNames.NetworkEngineer))
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.InvalidRequest,
                "The assigned engineer is invalid.");
        }
    }

    private async Task ResolveIncidentFromTelemetryAsync(
        Incident incident,
        DateTime timestampUtc,
        CancellationToken cancellationToken)
    {
        var previousStatus =
            incident.Status;

        incident.Status =
            IncidentStatuses.Resolved;

        incident.ResolvedAtUtc =
            timestampUtc;

        incident.ResolvedByUserId = Guid.Empty;

        incident.RecoveryStartedAtUtc = null;

        incident.UpdatedAtUtc = timestampUtc;

        incident.Version = Guid.NewGuid();

        _dbContext.IncidentStatusHistories.Add(
            new IncidentStatusHistory
            {
                Id = Guid.NewGuid(),
                IncidentId = incident.Id,
                FromStatus = previousStatus,
                ToStatus =
                    IncidentStatuses.Resolved,
                ChangedByUserId = Guid.Empty,
                ChangedAtUtc = timestampUtc,
                Note =
                    "Resolved from recovered telemetry"
            });

        await RecordAuditAsync(
            Guid.Empty,
            "IncidentResolvedFromTelemetry",
            incident.Id,
            "{}",
            cancellationToken);
    }

    private async Task SaveAndAuditIncidentAsync(
        Incident incident,
        Guid actorId,
        string action,
        CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await RecordAuditAsync(
                actorId,
                action,
                incident.Id,
                JsonSerializer.Serialize(new
                {
                    incident.Status,
                    incident.Severity
                }),
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "The incident changed concurrently.");
        }
        catch (DbUpdateException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "The incident could not be updated.");
        }
    }

    private async Task SaveAndAuditWorkOrderAsync(
        WorkOrder workOrder,
        Guid actorId,
        string action,
        CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await RecordAuditAsync(
                actorId,
                action,
                workOrder.Id,
                JsonSerializer.Serialize(new
                {
                    workOrder.Status,
                    workOrder.Priority,
                    workOrder.AssignedEngineerId
                }),
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "The work order changed concurrently.");
        }
        catch (DbUpdateException)
        {
            throw new IncidentManagementException(
                IncidentManagementErrorKind.Conflict,
                "The work order could not be updated.");
        }
    }

    private async Task RecordAuditAsync(
        Guid actorId,
        string action,
        Guid targetId,
        string details,
        CancellationToken cancellationToken)
    {
        _dbContext.AuditLogEntries.Add(
            new AuditLogEntry
            {
                Id = Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow,
                ActorUserId = actorId,
                Action = action,
                TargetUserId = actorId,
                TargetEmail = null,
                Details =
                    JsonSerializer.Serialize(new
                    {
                        targetId,
                        details
                    })
            });

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    private async Task AcquireIncidentGenerationLockAsync(
        Guid towerId,
        CancellationToken cancellationToken)
    {
        if (!_dbContext.Database.IsNpgsql())
        {
            return;
        }

        var key =
            $"incident:{towerId:N}";

        await _dbContext.Database
            .ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtext({key})::bigint)",
                cancellationToken);
    }

    private async Task<IReadOnlyList<WorkOrderDto>>
        GetWorkOrderDtosByIncidentAsync(
            Guid incidentId,
            CancellationToken cancellationToken)
    {
        var rows = await SelectWorkOrderRows(
                _dbContext.WorkOrders
                    .AsNoTracking()
                    .Where(workOrder =>
                        workOrder.IncidentId ==
                        incidentId))
            .ToListAsync(cancellationToken);

        return rows.Select(MapWorkOrder).ToArray();
    }

    private IQueryable<IncidentRow>
        SelectIncidentRows(
            IQueryable<Incident> incidents)
    {
        return
            from incident in incidents

            join tower in _dbContext.CellTowers
                .AsNoTracking()

            on incident.TowerId equals tower.Id

            select new IncidentRow(
                incident.Id,
                incident.TowerId,
                tower.TowerCode,
                tower.Name,
                tower.Region,
                incident.Title,
                incident.Description,
                incident.Severity,
                incident.Status,
                incident.Source,
                incident.IsSimulated,
                incident.OpenedAtUtc,
                incident.AcknowledgedAtUtc,
                incident.InvestigatingAtUtc,
                incident.ResolvedAtUtc,
                incident.ClosedAtUtc,
                incident.LastTelemetryAtUtc,
                incident.UpdatedAtUtc);
    }

    private IQueryable<WorkOrderRow>
        SelectWorkOrderRows(
            IQueryable<WorkOrder> workOrders)
    {
        return
            from workOrder in workOrders

            join tower in _dbContext.CellTowers
                .AsNoTracking()

            on workOrder.TowerId equals tower.Id

            join engineer in _dbContext.Users
                .AsNoTracking()

            on workOrder.AssignedEngineerId
                equals engineer.Id into
                engineerJoin

            from engineer in engineerJoin
                .DefaultIfEmpty()

            select new WorkOrderRow(
                workOrder.Id,
                workOrder.IncidentId,
                workOrder.TowerId,
                tower.TowerCode,
                tower.Name,
                workOrder.Title,
                workOrder.Description,
                workOrder.Priority,
                workOrder.Status,
                workOrder.AssignedEngineerId,
                engineer == null
                    ? null
                    : engineer.DisplayName,
                workOrder.DueAtUtc,
                workOrder.CreatedAtUtc,
                workOrder.AssignedAtUtc,
                workOrder.StartedAtUtc,
                workOrder.CompletedAtUtc,
                workOrder.ClosedAtUtc,
                workOrder.UpdatedAtUtc);
    }

    private static IncidentDto MapIncident(
        IncidentRow row)
    {
        decimal? mttrMinutes =
            row.ResolvedAtUtc.HasValue
                ? (decimal)(
                    row.ResolvedAtUtc.Value -
                    row.OpenedAtUtc)
                    .TotalMinutes
                : null;

        return new IncidentDto(
            row.Id,
            row.TowerId,
            row.TowerCode,
            row.TowerName,
            row.Region,
            row.Title,
            row.Description,
            row.Severity,
            row.Status,
            row.Source,
            row.IsSimulated,
            row.OpenedAtUtc,
            row.AcknowledgedAtUtc,
            row.InvestigatingAtUtc,
            row.ResolvedAtUtc,
            row.ClosedAtUtc,
            row.LastTelemetryAtUtc,
            mttrMinutes.HasValue
                ? Math.Round(
                    mttrMinutes.Value,
                    2)
                : null,
            row.UpdatedAtUtc);
    }

    private static WorkOrderDto MapWorkOrder(
        WorkOrderRow row)
    {
        return new WorkOrderDto(
            row.Id,
            row.IncidentId,
            row.TowerId,
            row.TowerCode,
            row.TowerName,
            row.Title,
            row.Description,
            row.Priority,
            row.Status,
            row.AssignedEngineerId,
            row.AssignedEngineerName,
            row.DueAtUtc,
            row.CreatedAtUtc,
            row.AssignedAtUtc,
            row.StartedAtUtc,
            row.CompletedAtUtc,
            row.ClosedAtUtc,
            row.UpdatedAtUtc);
    }

    private sealed record IncidentRow(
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
        DateTime UpdatedAtUtc
    );

    private sealed record WorkOrderRow(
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
}
