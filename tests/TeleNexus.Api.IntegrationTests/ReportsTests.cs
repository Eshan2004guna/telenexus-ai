using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.Intelligence;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Application.Reporting;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[Collection("UserManagement")]
public sealed class ReportsTests(UserManagementFactory factory)
{
    private HttpClient Viewer()
    {
        var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ViewerToken);
        return client;
    }

    private static string Url(DateTime from, DateTime to, string region, bool simulated = true) =>
        $"/api/reports/operations?fromUtc={Uri.EscapeDataString(from.ToString("O"))}&toUtc={Uri.EscapeDataString(to.ToString("O"))}&region={Uri.EscapeDataString(region)}&isSimulated={simulated.ToString().ToLowerInvariant()}";

    [Fact]
    public async Task Anonymous_reports_are_rejected()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/reports/operations");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_ranges_and_query_parameters_are_rejected()
    {
        using var client = Viewer();
        var now = DateTime.UtcNow;
        foreach (var url in new[]
        {
            Url(now, now.AddHours(-1), "Western"),
            Url(now.AddDays(-8), now, "Western"),
            Url(now, now.AddHours(2), "Western"),
            "/api/reports/operations?fromUtc=invalid",
            "/api/reports/operations?toUtc=0001-01-01T00%3A00%3A00Z",
            "/api/reports/operations?region=" + new string('x', 101),
            "/api/reports/operations?isSimulated=invalid"
        })
        {
            using var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Empty_selection_is_not_reported_as_healthy()
    {
        using var client = Viewer();
        var end = DateTime.UtcNow;
        var report = await client.GetFromJsonAsync<OperationsReport>(
            Url(end.AddHours(-2), end, $"Empty-{Guid.NewGuid():N}"));
        Assert.NotNull(report);
        Assert.Equal(0, report.RegisteredTowers);
        Assert.Equal(0, report.Network.Samples);
        Assert.Null(report.Network.AverageAvailability);
        Assert.Null(report.Network.AverageLatency);
        Assert.Empty(report.Regions);
        Assert.Equal(2, report.Trend.Count);
        Assert.All(report.Trend, t => Assert.Null(t.Kpis.AverageAvailability));
        Assert.Empty(report.Risk.HighestRisk);
        Assert.Equal(0, report.Incidents.Opened);
        Assert.Equal(0, report.WorkOrders.Created);
    }

    [Fact]
    public async Task Report_honors_half_open_range_region_and_simulation_source()
    {
        using var client = Viewer();
        var end = DateTime.UtcNow.AddMinutes(-5);
        var start = end.AddHours(-3);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var outside = Guid.NewGuid();
        var area = $"Report-{a:N}";
        var ids = new[] { a, b, outside };
        CellTower Tower(Guid id, string region) => new()
        {
            Id = id, TowerCode = $"TWR-RP-{id:N}", Name = "Report test",
            Region = region, Technology = "4G", Status = "Operational",
            Latitude = 6.9m, Longitude = 79.8m
        };
        TowerTelemetry Sample(Guid tower, DateTime time, decimal latency, bool simulated = true, string state = "Operational") => new()
        {
            TowerId = tower, TimestampUtc = time, LatencyMs = latency, PacketLossPercent = 1,
            NetworkUtilizationPercent = 30, AvailabilityPercent = 98, DownloadMbps = 100,
            UploadMbps = 20, RsrpDbm = -85, RsrqDb = -9, SinrDb = 20,
            ConnectedDeviceCount = 10, HealthState = state, IsSimulated = simulated
        };
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
                db.CellTowers.AddRange(Tower(a, area), Tower(b, area), Tower(outside, $"{area}-outside"));
                db.TowerTelemetry.AddRange(
                    Sample(a, start, 20), Sample(a, start.AddMinutes(10), 40),
                    Sample(a, start.AddMinutes(11), 1, state: "Unknown"),
                    Sample(b, start.AddHours(2), 300, state: "Offline"),
                    Sample(a, end, 999), Sample(a, start.AddSeconds(-1), 999),
                    Sample(outside, start.AddMinutes(2), 999),
                    Sample(a, start.AddMinutes(5), 90, simulated: false));
                var resolved = new Incident
                {
                    TowerId = a, Severity = "High", Status = "Resolved", IsSimulated = true,
                    Title = "Resolved report check", Description = "Test only",
                    OpenedAtUtc = start, ResolvedAtUtc = start.AddMinutes(30),
                    CreatedByUserId = factory.AdministratorId
                };
                var open = new Incident
                {
                    TowerId = b, Severity = "Critical", Status = "Open", IsSimulated = true,
                    Title = "Open report check", Description = "Test only",
                    OpenedAtUtc = start.AddMinutes(1), CreatedByUserId = factory.AdministratorId
                };
                // A non-simulated cohort on the same region is not counted by the simulated report.
                var other = new Incident
                {
                    TowerId = a, Severity = "Low", Status = "Closed", IsSimulated = false,
                    Title = "Non simulated test", Description = "Test only",
                    OpenedAtUtc = start, ClosedAtUtc = end, CreatedByUserId = factory.AdministratorId
                };
                db.Incidents.AddRange(resolved, open, other);
                db.WorkOrders.AddRange(new WorkOrder
                {
                    IncidentId = resolved.Id, TowerId = a, Title = "Completed report check",
                    Description = "Test only", Status = "Completed", CreatedAtUtc = start.AddMinutes(1),
                    CompletedAtUtc = start.AddMinutes(21), CreatedByUserId = factory.AdministratorId
                }, new WorkOrder
                {
                    IncidentId = open.Id, TowerId = b, Title = "Overdue report check",
                    Description = "Test only", Status = "Open", CreatedAtUtc = start.AddMinutes(2),
                    DueAtUtc = start.AddMinutes(3), CreatedByUserId = factory.AdministratorId
                }, new WorkOrder
                {
                    IncidentId = other.Id, TowerId = a, Title = "Other source",
                    Description = "Test only", Status = "Closed", CreatedAtUtc = start.AddMinutes(5),
                    CreatedByUserId = factory.AdministratorId
                });
                await db.SaveChangesAsync();
            }
            var r = await client.GetFromJsonAsync<OperationsReport>(Url(start, end, area));
            Assert.NotNull(r);
            Assert.True(r.Scope.IsSimulated);
            Assert.Equal(2, r.RegisteredTowers);
            Assert.Equal(4, r.Network.Samples);
            Assert.Equal(3, r.Network.ValidSamples);
            Assert.Equal<decimal?>(120m, r.Network.AverageLatency);
            Assert.Equal<decimal?>(98m, r.Network.AverageAvailability);
            Assert.Equal(2, r.Network.ReportingTowers);
            Assert.Equal(area, Assert.Single(r.Regions).Region);
            Assert.Equal(3, r.Trend.Count);
            Assert.Equal(3, r.Trend[0].Kpis.Samples);
            Assert.Null(r.Trend[1].Kpis.AverageLatency);
            Assert.Equal(1, r.Trend[2].Kpis.Samples);
            Assert.Equal(2, r.Incidents.Opened);
            Assert.Equal(1, r.Incidents.CurrentlyActive);
            Assert.Equal(1, r.Incidents.ResolvedWithinWindow);
            Assert.Equal<double?>(30d, r.Incidents.AverageResolutionMinutes);
            Assert.Equal(2, r.WorkOrders.Created);
            Assert.Equal(1, r.WorkOrders.CurrentlyOverdue);
            Assert.Equal(1, r.WorkOrders.CompletedWithinWindow);
            Assert.Equal<double?>(20d, r.WorkOrders.AverageCompletionMinutes);
            Assert.Equal(1, r.Risk.AssessedTowers);
            Assert.Equal(1, r.Risk.UnscoredTowers);
            Assert.Equal("Critical", Assert.Single(r.Risk.HighestRisk).RiskLevel);

            var recorded = await client.GetFromJsonAsync<OperationsReport>(Url(start, end, area, false));
            Assert.NotNull(recorded);
            Assert.False(recorded.Scope.IsSimulated);
            Assert.Equal(1, recorded.Network.Samples);
            Assert.Equal<decimal?>(90m, recorded.Network.AverageLatency);
            Assert.Equal(1, recorded.Incidents.Opened);
            Assert.Equal(1, recorded.WorkOrders.Created);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
            db.WorkOrders.RemoveRange(await db.WorkOrders.Where(w => ids.Contains(w.TowerId)).ToListAsync());
            db.Incidents.RemoveRange(await db.Incidents.Where(i => ids.Contains(i.TowerId)).ToListAsync());
            db.TowerTelemetry.RemoveRange(await db.TowerTelemetry.Where(s => ids.Contains(s.TowerId)).ToListAsync());
            db.CellTowers.RemoveRange(await db.CellTowers.Where(t => ids.Contains(t.Id)).ToListAsync());
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Over_budget_repository_result_never_becomes_a_partial_report()
    {
        var service = new OperationsReportService(new OverBudget(),
            new NetworkIntelligenceEngine(new IncidentManagementOptions(), new NetworkMonitoringOptions()));
        var now = DateTime.UtcNow;
        Assert.Null(await service.BuildAsync(new ReportScope(now.AddHours(-1), now, null, true), now, default));
    }

    private sealed class OverBudget : IReportRepository
    {
        public Task<ReportData?> ReadAsync(ReportScope scope, CancellationToken ct) => Task.FromResult<ReportData?>(null);
    }
}
