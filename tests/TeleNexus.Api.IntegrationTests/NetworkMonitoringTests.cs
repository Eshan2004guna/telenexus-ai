using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TeleNexus.Api.NetworkMonitoring;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[Collection("UserManagement")]
public sealed class NetworkMonitoringTests
{
    private readonly UserManagementFactory _factory;

    public NetworkMonitoringTests(
        UserManagementFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void Telemetry_generation_is_deterministic_and_valid()
    {
        var options =
            new NetworkMonitoringOptions
            {
                Seed = 12345
            };

        var generator =
            new NetworkTelemetryGenerator(options);

        var tower = new CellTower
        {
            Id = Guid.NewGuid(),
            TowerCode = "TWR-DETERMINISTIC",
            Name = "Deterministic Tower",
            Region = "Western",
            Latitude = 6.9m,
            Longitude = 79.8m,
            Technology = "5G",
            Status = "Operational"
        };

        var timestamp =
            new DateTime(
                2026,
                12,
                27,
                12,
                0,
                0,
                DateTimeKind.Utc);

        var first =
            generator.Generate(
                tower,
                timestamp);

        var second =
            generator.Generate(
                tower,
                timestamp);

        Assert.Equal(
            first.LatencyMs,
            second.LatencyMs);

        Assert.Equal(
            first.PacketLossPercent,
            second.PacketLossPercent);

        Assert.Equal(
            first.DownloadMbps,
            second.DownloadMbps);

        Assert.Equal(
            first.HealthState,
            second.HealthState);

        TelecomKpiValidator.Validate(first);
    }

    [Fact]
    public async Task Topology_and_history_are_consistent()
    {
        var towerIds =
            await CreateTestTowersAsync();

        try
        {
            using var scope =
                _factory.Services.CreateScope();

            var service =
                scope.ServiceProvider.GetRequiredService<
                    INetworkMonitoringService>();

            var generated =
                await service.GenerateOnceAsync();

            Assert.Equal(
                2,
                generated);

            var topology =
                await service.GetTopologyAsync();

            Assert.Equal(
                2,
                topology.Nodes.Count(
                    node =>
                        towerIds.Contains(
                            node.TowerId ??
                            Guid.Empty)));

            Assert.Single(
                topology.Links.Where(link =>
                    link.IsSimulated));

            var query =
                new TelemetryHistoryQuery
                {
                    Page = 1,
                    PageSize = 100,
                    FromUtc =
                        DateTime.UtcNow.AddMinutes(-1),
                    ToUtc =
                        DateTime.UtcNow.AddMinutes(1)
                };

            var history =
                await service.GetHistoryAsync(
                    towerIds[0],
                    query);

            Assert.Equal(
                1,
                history.TotalCount);
        }
        finally
        {
            await CleanupTestTowersAsync(
                towerIds);
        }
    }

    [Fact]
    public async Task Role_based_monitoring_authorization_is_enforced()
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
                "/api/network-monitoring/current");

        Assert.Equal(
            HttpStatusCode.OK,
            readResponse.StatusCode);

        var controlResponse =
            await viewerClient.PostAsync(
                "/api/network-monitoring/simulation/start",
                null);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            controlResponse.StatusCode);

        using var adminClient =
            _factory.CreateClient();

        adminClient.Timeout =
            TimeSpan.FromSeconds(5);

        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        var adminResponse =
            await adminClient.PostAsync(
                "/api/network-monitoring/simulation/start",
                null);

        Assert.Equal(
            HttpStatusCode.OK,
            adminResponse.StatusCode);

        await adminClient.PostAsync(
            "/api/network-monitoring/simulation/stop",
            null);
    }

    [Fact]
    public void Background_worker_is_registered_once()
    {
        var hostedServices =
            _factory.Services
                .GetServices<IHostedService>()
                .OfType<
                    NetworkSimulationBackgroundService>()
                .ToArray();

        Assert.Single(hostedServices);
    }

    [Fact]
    public void Simulation_lifecycle_can_start_and_stop()
    {
        var coordinator =
            _factory.Services.GetRequiredService<
                NetworkSimulationCoordinator>();

        coordinator.Stop();

        Assert.False(
            coordinator.GetStatus().Enabled);

        Assert.True(
            coordinator.Start());

        Assert.True(
            coordinator.GetStatus().Enabled);

        coordinator.Stop();

        Assert.False(
            coordinator.GetStatus().Enabled);
    }

    private async Task<Guid[]> CreateTestTowersAsync()
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        var towerIds = new[]
        {
            Guid.NewGuid(),
            Guid.NewGuid()
        };

        dbContext.CellTowers.AddRange(
            new CellTower
            {
                Id = towerIds[0],
                TowerCode =
                    $"TWR-MON-{Guid.NewGuid():N}",
                Name = "Monitoring Test Tower A",
                Region = "Western",
                Latitude = 6.9m,
                Longitude = 79.8m,
                Technology = "4G",
                Status = "Operational",
                CreatedAt = DateTime.UtcNow
            },
            new CellTower
            {
                Id = towerIds[1],
                TowerCode =
                    $"TWR-MON-{Guid.NewGuid():N}",
                Name = "Monitoring Test Tower B",
                Region = "Western",
                Latitude = 6.95m,
                Longitude = 79.85m,
                Technology = "5G",
                Status = "Operational",
                CreatedAt = DateTime.UtcNow
            });

        await dbContext.SaveChangesAsync();

        return towerIds;
    }

    private async Task CleanupTestTowersAsync(
        Guid[] towerIds)
    {
        using var scope =
            _factory.Services.CreateScope();

        var dbContext =
            scope.ServiceProvider.GetRequiredService<
                TeleNexusDbContext>();

        var nodeIds = await dbContext.NetworkNodes
            .Where(node =>
                node.TowerId.HasValue &&
                towerIds.Contains(
                    node.TowerId.Value))
            .Select(node => node.Id)
            .ToListAsync();

        var links = await dbContext.NetworkLinks
            .Where(link =>
                nodeIds.Contains(
                    link.SourceNodeId) ||
                nodeIds.Contains(
                    link.TargetNodeId))
            .ToListAsync();

        dbContext.NetworkLinks.RemoveRange(links);

        var nodes = await dbContext.NetworkNodes
            .Where(node =>
                node.TowerId.HasValue &&
                towerIds.Contains(
                    node.TowerId.Value))
            .ToListAsync();

        dbContext.NetworkNodes.RemoveRange(nodes);

        var telemetry =
            await dbContext.TowerTelemetry
                .Where(item =>
                    towerIds.Contains(
                        item.TowerId))
                .ToListAsync();

        dbContext.TowerTelemetry.RemoveRange(
            telemetry);

        var towers = await dbContext.CellTowers
            .Where(tower =>
                towerIds.Contains(tower.Id))
            .ToListAsync();

        dbContext.CellTowers.RemoveRange(towers);

        await dbContext.SaveChangesAsync();
    }
}
