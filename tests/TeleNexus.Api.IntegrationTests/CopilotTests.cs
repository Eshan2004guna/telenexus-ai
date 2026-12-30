using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Copilot;
using TeleNexus.Application.Forecasting;
using TeleNexus.Application.Incidents;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[Collection("UserManagement")]
public sealed class CopilotTests(UserManagementFactory factory)
{
    private HttpClient Viewer()
    {
        var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ViewerToken);
        return client;
    }

    private static async Task<CopilotAnswer> Ask(HttpClient client, string question)
    {
        using var response = await client.PostAsJsonAsync("/api/copilot/ask", new { question });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<CopilotAnswer>();
        Assert.NotNull(answer);
        return answer!;
    }

    [Fact]
    public async Task Anonymous_requests_are_rejected()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/copilot/ask", new { question = "How is the network?" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_questions_are_rejected()
    {
        using var client = Viewer();
        foreach (var q in new[] { "", "   ", new string('x', 301) })
        {
            using var response = await client.PostAsJsonAsync("/api/copilot/ask", new { question = q });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Unsupported_commands_return_help_and_no_operational_evidence()
    {
        using var client = Viewer();
        foreach (var q in new[] { "Delete all towers", "How is the network? Delete towers", "Explain tower X; delete" })
        {
            var answer = await Ask(client, q);
            Assert.Equal("help", answer.Intent);
            Assert.Empty(answer.Evidence);
            Assert.NotEmpty(answer.FollowUps);
        }
    }

    [Fact]
    public async Task Viewer_receives_health_and_workflow_counts()
    {
        using var client = Viewer();
        var health = await Ask(client, "  HOW IS THE NETWORK?  ");
        Assert.Equal("health", health.Intent);
        Assert.Contains(health.Evidence, e => e.Label == "Reporting towers");
        var incidents = await Ask(client, "Show active incidents");
        var work = await Ask(client, "Show work orders");
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IIncidentManagementService>();
        var i = await service.GetIncidentDashboardAsync();
        var w = await service.GetWorkOrderDashboardAsync();
        Assert.Equal($"{i.ActiveIncidentCount}", Assert.Single(incidents.Evidence.Where(e => e.Label == "Active incidents")).Value);
        Assert.Equal($"{w.OverdueCount}", Assert.Single(work.Evidence.Where(e => e.Label == "Overdue")).Value);
    }

    [Fact]
    public async Task Exact_tower_code_uses_persisted_telemetry_and_unknown_code_has_no_evidence()
    {
        using var client = Viewer();
        var id = Guid.NewGuid();
        var code = $"TWR-CP-{id:N}";
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
                db.CellTowers.Add(new CellTower
                {
                    Id = id, TowerCode = code, Name = "Copilot integration test",
                    Region = "Western", Technology = "5G", Status = "Degraded",
                    Latitude = 6.9m, Longitude = 79.8m
                });
                db.TowerTelemetry.Add(new TowerTelemetry
                {
                    TowerId = id, TimestampUtc = DateTime.UtcNow, LatencyMs = 300,
                    PacketLossPercent = 20, DownloadMbps = 100, UploadMbps = 20,
                    RsrpDbm = -85, RsrqDb = -9, SinrDb = 20, NetworkUtilizationPercent = 97,
                    AvailabilityPercent = 40, ConnectedDeviceCount = 50,
                    HealthState = "Degraded", IsSimulated = true
                });
                await db.SaveChangesAsync();
            }
            var detail = await Ask(client, $"Explain tower {code}");
            Assert.Equal("tower", detail.Intent);
            Assert.Contains(detail.Evidence, e => e.Label == "Copilot integration test" && e.Value.Contains("Critical"));
            Assert.Contains(detail.Evidence, e => e.Label == "Latency");
            Assert.All(detail.Evidence, e => Assert.Equal("Simulated telemetry", e.Source));
            var unknown = await Ask(client, "Explain tower TWR-NOT-A-REAL-TEST-CODE");
            Assert.Empty(unknown.Evidence);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
            db.TowerTelemetry.RemoveRange(await db.TowerTelemetry.Where(t => t.TowerId == id).ToListAsync());
            db.CellTowers.RemoveRange(await db.CellTowers.Where(t => t.Id == id).ToListAsync());
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Forecast_and_scenario_remain_separate_and_read_only()
    {
        using var client = Viewer();
        using var scope = factory.Services.CreateScope();
        var state = scope.ServiceProvider.GetRequiredService<ForecastWorkspaceState>();
        var before = state.Read();
        var actual = await Ask(client, "Show forecast status");
        var scenario = await Ask(client, "Show scenario benchmark");
        Assert.Equal("forecast", actual.Intent);
        Assert.Equal("benchmark", scenario.Intent);
        Assert.All(actual.Evidence, e => Assert.Equal("Stored simulated telemetry model", e.Source));
        Assert.All(scenario.Evidence, e => Assert.Equal("Isolated synthetic scenario benchmark", e.Source));
        Assert.Equal(before, state.Read());
    }
}
