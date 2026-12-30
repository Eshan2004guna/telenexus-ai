using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TeleNexus.Api.Incidents;
using TeleNexus.Application.Incidents;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[Collection("UserManagement")]
public sealed class IncidentManagementTests
{
    private readonly UserManagementFactory _factory;

    public IncidentManagementTests(
        UserManagementFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Manual_incident_lifecycle_and_duplicate_prevention()
    {
        var towerId =
            await CreateTowerAsync();

        try
        {
            using var client =
                _factory.CreateClient();

            client.Timeout =
                TimeSpan.FromSeconds(5);

            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.AdministratorToken);

            var request =
                new CreateIncidentRequest
                {
                    TowerId = towerId,
                    Title =
                        "Manual lifecycle incident",
                    Description =
                        "Manual integration test incident",
                    Severity =
                        IncidentSeverities.High
                };

            var createResponse =
                await client.PostAsJsonAsync(
                    "/api/incidents",
                    request);

            Assert.Equal(
                HttpStatusCode.Created,
                createResponse.StatusCode);

            var incident =
                await createResponse.Content
                    .ReadFromJsonAsync<
                        IncidentDto>();

            Assert.NotNull(incident);

            var duplicateResponse =
                await client.PostAsJsonAsync(
                    "/api/incidents",
                    request);

            Assert.Equal(
                HttpStatusCode.Conflict,
                duplicateResponse.StatusCode);

            var acknowledgeResponse =
                await client.PostAsync(
                    $"/api/incidents/{incident.Id}/acknowledge",
                    null);

            Assert.Equal(
                HttpStatusCode.OK,
                acknowledgeResponse.StatusCode);

            var invalidTransition =
                await client.PutAsJsonAsync(
                    $"/api/incidents/{incident.Id}/status",
                    new TransitionIncidentRequest
                    {
                        Status =
                            IncidentStatuses.Closed
                    });

            Assert.Equal(
                HttpStatusCode.BadRequest,
                invalidTransition.StatusCode);

            foreach (var status in new[]
                     {
                         IncidentStatuses.Investigating,
                         IncidentStatuses.Resolved,
                         IncidentStatuses.Closed
                     })
            {
                var transition =
                    await client.PutAsJsonAsync(
                        $"/api/incidents/{incident.Id}/status",
                        new TransitionIncidentRequest
                        {
                            Status = status
                        });

                Assert.Equal(
                    HttpStatusCode.OK,
                    transition.StatusCode);
            }

            var detailResponse =
                await client.GetAsync(
                    $"/api/incidents/{incident.Id}");

            Assert.Equal(
                HttpStatusCode.OK,
                detailResponse.StatusCode);

            var detail =
                await detailResponse.Content
                    .ReadFromJsonAsync<
                        IncidentDetailDto>();

            Assert.NotNull(detail);
            Assert.Equal(
                IncidentStatuses.Closed,
                detail.Incident.Status);
            Assert.Equal(
                5,
                detail.StatusHistory.Count);
        }
        finally
        {
            await CleanupTowerAsync(
                towerId);
        }
    }

    [Fact]
    public async Task Automatic_generation_creates_one_incident()
    {
        var towerId =
            await CreateTowerAsync();

        try
        {
            await CreateAbnormalTelemetryAsync(
                towerId);

            using var client =
                _factory.CreateClient();

            client.Timeout =
                TimeSpan.FromSeconds(5);

            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.AdministratorToken);

            var generateResponse =
                await client.PostAsync(
                    "/api/incidents/generate",
                    null);

            Assert.Equal(
                HttpStatusCode.OK,
                generateResponse.StatusCode);

            var generated =
                await generateResponse.Content
                    .ReadFromJsonAsync<
                        GeneratedIncidentResponse>();

            Assert.NotNull(generated);
            Assert.Equal(
                1,
                generated.GeneratedIncidentCount);

            var repeatResponse =
                await client.PostAsync(
                    "/api/incidents/generate",
                    null);

            var repeated =
                await repeatResponse.Content
                    .ReadFromJsonAsync<
                        GeneratedIncidentResponse>();

            Assert.NotNull(repeated);
            Assert.Equal(
                0,
                repeated.GeneratedIncidentCount);

            var pageResponse =
                await client.GetAsync(
                    $"/api/incidents?towerId={towerId}");

            Assert.Equal(
                HttpStatusCode.OK,
                pageResponse.StatusCode);

            var page =
                await pageResponse.Content
                    .ReadFromJsonAsync<
                        IncidentPage>();

            Assert.NotNull(page);
            Assert.Single(page.Items);
            Assert.True(
                page.Items[0].IsSimulated);
            Assert.Equal(
                IncidentSeverities.Critical,
                page.Items[0].Severity);
        }
        finally
        {
            await CleanupTowerAsync(
                towerId);
        }
    }

    [Fact]
    public async Task Recovery_hysteresis_resolves_incident()
        {
            var towerId =
                await CreateTowerAsync();

            try
            {
                await CreateAbnormalTelemetryAsync(
                    towerId);

                using var client =
                    _factory.CreateClient();

                client.Timeout =
                    TimeSpan.FromSeconds(5);

                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        _factory.AdministratorToken);

                var generateResponse =
                    await client.PostAsync(
                        "/api/incidents/generate",
                        null);

                Assert.Equal(
                    HttpStatusCode.OK,
                    generateResponse.StatusCode);

                var pageResponse =
                    await client.GetAsync(
                        $"/api/incidents?towerId={towerId}");

                var page =
                    await pageResponse.Content
                        .ReadFromJsonAsync<
                            IncidentPage>();

                Assert.NotNull(page);
                Assert.Single(page.Items);

                var firstNormalTimestamp =
                    DateTime.UtcNow.AddMinutes(11);

                await CreateNormalTelemetryAsync(
                    towerId,
                    firstNormalTimestamp);

                var recoveryStartResponse =
                    await client.PostAsync(
                        "/api/incidents/generate",
                        null);

                Assert.Equal(
                    HttpStatusCode.OK,
                    recoveryStartResponse.StatusCode);

                var secondNormalTimestamp =
                    DateTime.UtcNow.AddMinutes(22);

                await CreateNormalTelemetryAsync(
                    towerId,
                    secondNormalTimestamp);

                var recoveryResponse =
                    await client.PostAsync(
                        "/api/incidents/generate",
                        null);

                Assert.Equal(
                    HttpStatusCode.OK,
                    recoveryResponse.StatusCode);

                var detailResponse =
                    await client.GetAsync(
                        $"/api/incidents/{page.Items[0].Id}");

                var detail =
                    await detailResponse.Content
                        .ReadFromJsonAsync<
                            IncidentDetailDto>();

                Assert.NotNull(detail);
                Assert.Equal(
                    IncidentStatuses.Resolved,
                    detail.Incident.Status);
                Assert.NotNull(
                    detail.Incident.ResolvedAtUtc);
        }
        finally
        {
            await CleanupTowerAsync(
                towerId);
        }
    }

    [Fact]
    public async Task Assigned_engineer_work_order_restrictions()
    {
        var towerId =
            await CreateTowerAsync();

        try
        {
            using var adminClient =
                _factory.CreateClient();

            adminClient.Timeout =
                TimeSpan.FromSeconds(5);

            adminClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.AdministratorToken);

            var incidentResponse =
                await adminClient.PostAsJsonAsync(
                    "/api/incidents",
                    new CreateIncidentRequest
                    {
                        TowerId = towerId,
                        Title =
                            "Work-order integration incident",
                        Description =
                            "Work-order authorization test",
                        Severity =
                            IncidentSeverities.High
                    });

            var incident =
                await incidentResponse.Content
                    .ReadFromJsonAsync<
                        IncidentDto>();

            Assert.NotNull(incident);

            var createWorkOrderResponse =
                await adminClient.PostAsJsonAsync(
                    "/api/work-orders",
                    new CreateWorkOrderRequest
                    {
                        IncidentId = incident.Id,
                        Title =
                            "Inspect failed radio carrier",
                        Description =
                            "Engineer remediation work",
                        Priority =
                            WorkOrderPriorities.High,
                        AssignedEngineerId =
                            _factory.EngineerId
                    });

            Assert.Equal(
                HttpStatusCode.Created,
                createWorkOrderResponse.StatusCode);

            var workOrder =
                await createWorkOrderResponse.Content
                    .ReadFromJsonAsync<
                        WorkOrderDto>();

            Assert.NotNull(workOrder);

            using var secondEngineerClient =
                _factory.CreateClient();

            secondEngineerClient.Timeout =
                TimeSpan.FromSeconds(5);

            secondEngineerClient
                .DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.SecondEngineerToken);

            var forbiddenResponse =
                await secondEngineerClient
                    .PutAsJsonAsync(
                        $"/api/work-orders/{workOrder.Id}/status",
                        new TransitionWorkOrderRequest
                        {
                            Status =
                                WorkOrderStatuses
                                    .InProgress
                        });

            Assert.Equal(
                HttpStatusCode.Forbidden,
                forbiddenResponse.StatusCode);

            using var engineerClient =
                _factory.CreateClient();

            engineerClient.Timeout =
                TimeSpan.FromSeconds(5);

            engineerClient.DefaultRequestHeaders
                .Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.EngineerToken);

            var engineerResponse =
                await engineerClient.PutAsJsonAsync(
                    $"/api/work-orders/{workOrder.Id}/status",
                    new TransitionWorkOrderRequest
                    {
                        Status =
                            WorkOrderStatuses
                                .InProgress
                    });

            Assert.Equal(
                HttpStatusCode.OK,
                engineerResponse.StatusCode);

            var noteResponse =
                await engineerClient.PostAsJsonAsync(
                    $"/api/work-orders/{workOrder.Id}/notes",
                    new CreateWorkOrderNoteRequest
                    {
                        Note =
                            "Carrier inspection completed."
                    });

            Assert.Equal(
                HttpStatusCode.Created,
                noteResponse.StatusCode);

            var reassignment = await adminClient.PutAsJsonAsync(
                $"/api/work-orders/{workOrder.Id}/assignment",
                new AssignWorkOrderRequest { AssignedEngineerId = _factory.SecondEngineerId });
            Assert.Equal(HttpStatusCode.OK, reassignment.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await engineerClient.PostAsJsonAsync($"/api/work-orders/{workOrder.Id}/notes",
                    new CreateWorkOrderNoteRequest { Note = "Former assignee must not add notes." })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await engineerClient.PutAsJsonAsync($"/api/work-orders/{workOrder.Id}/status",
                    new TransitionWorkOrderRequest { Status = WorkOrderStatuses.InProgress })).StatusCode);
            Assert.Equal(HttpStatusCode.OK,
                (await secondEngineerClient.PutAsJsonAsync($"/api/work-orders/{workOrder.Id}/status",
                    new TransitionWorkOrderRequest { Status = WorkOrderStatuses.InProgress })).StatusCode);

            var completedResponse =
                await adminClient.PutAsJsonAsync(
                    $"/api/work-orders/{workOrder.Id}/status",
                    new TransitionWorkOrderRequest
                    {
                        Status =
                            WorkOrderStatuses.Completed
                    });

            Assert.Equal(
                HttpStatusCode.OK,
                completedResponse.StatusCode);

            var closedResponse =
                await adminClient.PutAsJsonAsync(
                    $"/api/work-orders/{workOrder.Id}/status",
                    new TransitionWorkOrderRequest
                    {
                        Status =
                            WorkOrderStatuses.Closed
                    });

            Assert.Equal(
                HttpStatusCode.OK,
                closedResponse.StatusCode);

            var detailResponse =
                await engineerClient.GetAsync(
                    $"/api/work-orders/{workOrder.Id}");

            Assert.Equal(
                HttpStatusCode.OK,
                detailResponse.StatusCode);

            var detail =
                await detailResponse.Content
                    .ReadFromJsonAsync<
                        WorkOrderDetailDto>();

            Assert.NotNull(detail);
            Assert.Equal(
                WorkOrderStatuses.Closed,
                detail.WorkOrder.Status);
            Assert.Single(
                detail.Notes);
        }
        finally
        {
            await CleanupTowerAsync(
                towerId);
        }
    }

    [Fact]
    public async Task Role_permissions_are_enforced()
    {
        var towerId =
            await CreateTowerAsync();

        try
        {
            using var viewerClient =
                _factory.CreateClient();

            viewerClient.Timeout =
                TimeSpan.FromSeconds(5);

            viewerClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.ViewerToken);

            var readResponse =
                await viewerClient.GetAsync(
                    "/api/incidents");

            Assert.Equal(
                HttpStatusCode.OK,
                readResponse.StatusCode);

            var createResponse =
                await viewerClient.PostAsJsonAsync(
                    "/api/incidents",
                    new CreateIncidentRequest
                    {
                        TowerId = towerId,
                        Title =
                            "Forbidden incident",
                        Description =
                            "Viewer must not create incidents",
                        Severity =
                            IncidentSeverities.Low
                    });

            Assert.Equal(
                HttpStatusCode.Forbidden,
                createResponse.StatusCode);

            using var engineerClient =
                _factory.CreateClient();

            engineerClient.Timeout =
                TimeSpan.FromSeconds(5);

            engineerClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _factory.EngineerToken);

            var engineerCreate =
                await engineerClient.PostAsJsonAsync(
                    "/api/incidents",
                    new CreateIncidentRequest
                    {
                        TowerId = towerId,
                        Title =
                            "Engineer incident",
                        Description =
                            "Engineer can create incidents",
                        Severity =
                            IncidentSeverities.Medium
                    });

            Assert.Equal(
                HttpStatusCode.Created,
                engineerCreate.StatusCode);
        }
        finally
        {
            await CleanupTowerAsync(
                towerId);
        }
    }

    [Fact]
    public async Task Engineer_directory_is_available_only_to_work_order_managers()
    {
        using var client = _factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/work-orders/engineers")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", _factory.ViewerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/work-orders/engineers")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", _factory.EngineerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/work-orders/engineers")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", _factory.OperationsManagerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/users")).StatusCode);
        var response = await client.GetAsync("/api/work-orders/engineers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var engineers = await response.Content.ReadFromJsonAsync<AssignableEngineerDto[]>();
        Assert.NotNull(engineers);
        Assert.Contains(engineers, item => item.Id == _factory.EngineerId);
        Assert.Contains(engineers, item => item.Id == _factory.SecondEngineerId);
        Assert.DoesNotContain(engineers, item => item.Id == _factory.AdministratorId);
    }

    [Fact]
    public async Task Synthetic_recovery_does_not_resolve_manual_incident()
    {
        var towerId = await CreateTowerAsync();
        try
        {
            using var client = _factory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", _factory.AdministratorToken);
            var created = await client.PostAsJsonAsync("/api/incidents", new CreateIncidentRequest
            {
                TowerId = towerId,
                Title = "Manual incident remains open",
                Description = "Synthetic telemetry cannot resolve manual reports.",
                Severity = IncidentSeverities.High
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var incident = await created.Content.ReadFromJsonAsync<IncidentDto>();
            Assert.NotNull(incident);
            var now = DateTime.UtcNow;
            await CreateNormalTelemetryAsync(towerId, now.AddMinutes(11));
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsync("/api/incidents/generate", null)).StatusCode);
            await CreateNormalTelemetryAsync(towerId, now.AddMinutes(22));
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsync("/api/incidents/generate", null)).StatusCode);
            var detail = await client.GetFromJsonAsync<IncidentDetailDto>($"/api/incidents/{incident.Id}");
            Assert.NotNull(detail);
            Assert.Equal(IncidentStatuses.Open, detail.Incident.Status);
            Assert.False(detail.Incident.IsSimulated);
            Assert.Single(detail.StatusHistory);
        }
        finally
        {
            await CleanupTowerAsync(towerId);
        }
    }

    [Fact]
    public void Incident_background_worker_is_registered_once()
    {
        var hostedServices =
            _factory.Services
                .GetServices<IHostedService>()
                .OfType<
                    IncidentGenerationBackgroundService>()
                .ToArray();

        Assert.Single(hostedServices);
    }

    private async Task<Guid> CreateTowerAsync()
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        var tower = new CellTower
        {
            Id = Guid.NewGuid(),
            TowerCode =
                $"TWR-INC-{Guid.NewGuid():N}",
            Name =
                "Incident Integration Test Tower",
            Region = "Western",
            Latitude = 6.9m,
            Longitude = 79.8m,
            Technology = "5G",
            Status = "Operational",
            CreatedAt = DateTime.UtcNow
        };

        dbContext.CellTowers.Add(tower);

        await dbContext.SaveChangesAsync();

        return tower.Id;
    }

    private async Task CreateAbnormalTelemetryAsync(
        Guid towerId)
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        dbContext.TowerTelemetry.Add(
            new TowerTelemetry
            {
                Id = Guid.NewGuid(),
                TowerId = towerId,
                TimestampUtc =
                    DateTime.UtcNow,
                LatencyMs = 300m,
                PacketLossPercent = 20m,
                DownloadMbps = 10m,
                UploadMbps = 2m,
                RsrpDbm = -120m,
                RsrqDb = -16m,
                SinrDb = -5m,
                NetworkUtilizationPercent = 96m,
                ConnectedDeviceCount = 0,
                AvailabilityPercent = 40m,
                HealthState = "Offline",
                IsSimulated = true
            });

        await dbContext.SaveChangesAsync();
    }

    private async Task CreateNormalTelemetryAsync(
        Guid towerId,
        DateTime timestampUtc)
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        dbContext.TowerTelemetry.Add(
            new TowerTelemetry
            {
                Id = Guid.NewGuid(),
                TowerId = towerId,
                TimestampUtc = timestampUtc,
                LatencyMs = 20m,
                PacketLossPercent = 0.1m,
                DownloadMbps = 100m,
                UploadMbps = 20m,
                RsrpDbm = -90m,
                RsrqDb = -8m,
                SinrDb = 20m,
                NetworkUtilizationPercent = 30m,
                ConnectedDeviceCount = 100,
                AvailabilityPercent = 99.9m,
                HealthState = "Operational",
                IsSimulated = true
            });

        await dbContext.SaveChangesAsync();
    }

    private async Task CleanupTowerAsync(
        Guid towerId)
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        var tower =
            await dbContext.CellTowers
                .SingleOrDefaultAsync(
                    item =>
                        item.Id == towerId);

        if (tower is not null)
        {
            dbContext.CellTowers.Remove(tower);

            await dbContext.SaveChangesAsync();
        }
    }

    private sealed record GeneratedIncidentResponse(
        int GeneratedIncidentCount
    );
}
