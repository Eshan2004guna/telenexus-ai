using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.Intelligence;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Domain.Entities;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

public sealed class NetworkIntelligenceEngineTests
{
    private readonly NetworkIntelligenceEngine _engine =
        new(new IncidentManagementOptions(), new NetworkMonitoringOptions());

    private static readonly DateTime Now = new(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc);

    private static TowerTelemetryDto Normal() => new(
        Guid.NewGuid(), Guid.NewGuid(), "TWR-AI-TEST", "Intelligence test", "Western", "5G",
        Now, 25m, 0.3m, 100m, 20m, -85m, -9m, 20m, 30m, 50, 99.9m, "Operational", true);

    [Fact]
    public void Healthy_and_critical_scores_are_bounded_and_explainable()
    {
        var normal = Normal();
        var healthy = _engine.Assess(normal, Now);
        Assert.Equal<int?>(100, healthy.HealthScore);
        Assert.Equal("Low", healthy.RiskLevel);
        Assert.Empty(healthy.Signals);

        var unhealthy = _engine.Assess(normal with {
            PacketLossPercent = 20, LatencyMs = 300, NetworkUtilizationPercent = 97,
            AvailabilityPercent = 40
        }, Now);
        Assert.Equal<int?>(100, unhealthy.RiskScore);
        Assert.Equal<int?>(0, unhealthy.HealthScore);
        Assert.Equal("Critical", unhealthy.RiskLevel);
        Assert.Equal(4, unhealthy.Signals.Count);
        Assert.All(unhealthy.Signals, signal => Assert.False(string.IsNullOrWhiteSpace(signal.Recommendation)));
    }

    [Fact]
    public void Stale_future_and_invalid_samples_are_never_scored_healthy()
    {
        var normal = Normal();
        Assert.Null(_engine.Assess(normal with { TimestampUtc = Now.AddMinutes(-6) }, Now).RiskScore);
        Assert.Equal("Stale", _engine.Assess(normal with { TimestampUtc = Now.AddMinutes(-6) }, Now).DataQuality);
        Assert.Null(_engine.Assess(normal with { TimestampUtc = Now.AddMinutes(2) }, Now).HealthScore);
        Assert.Equal("Invalid", _engine.Assess(normal with { PacketLossPercent = 101 }, Now).DataQuality);
        Assert.Null(_engine.Assess(normal with { HealthState = "Unknown" }, Now).HealthScore);
    }

    [Fact]
    public void Historical_spike_is_flagged_even_below_static_threshold()
    {
        var sample = Normal() with { LatencyMs = 55 };
        var prior = Enumerable.Range(1, 15).Select(i => sample with {
            Id = Guid.NewGuid(), TimestampUtc = Now.AddMinutes(-i), LatencyMs = 25
        }).ToArray();
        var result = _engine.AnalyzeHistory(sample, prior.Append(sample), Now);
        Assert.Equal("Low", result.Assessment.RiskLevel);
        Assert.Equal("Ready", result.BaselineStatus);
        Assert.Equal(15, result.BaselineSamples);
        Assert.True(Assert.Single(result.HistoricalSignals.Where(s => s.Metric == "Latency")).IsAnomalous);
        Assert.All(result.HistoricalSignals.Where(s => s.Metric != "Latency"), s => Assert.False(s.IsAnomalous));
    }

    [Fact]
    public void Baseline_excludes_other_towers_sources_future_and_duplicates()
    {
        var sample = Normal();
        var earlier = sample with { TimestampUtc = Now.AddMinutes(-1) };
        var history = new[] {
            earlier, earlier with { Id = Guid.NewGuid() },
            sample, sample with { TimestampUtc = Now.AddMinutes(1) },
            earlier with { TowerId = Guid.NewGuid() },
            earlier with { IsSimulated = false },
            earlier with { TimestampUtc = Now.AddDays(-2) },
            earlier with { TimestampUtc = Now.AddMinutes(-2), AvailabilityPercent = -1 }
        };
        var result = _engine.AnalyzeHistory(sample, history, Now);
        Assert.Equal(1, result.BaselineSamples);
        Assert.Equal("Collecting", result.BaselineStatus);
        Assert.Empty(result.HistoricalSignals);
    }

    [Fact]
    public void Baseline_ignores_improvements_and_is_capped()
    {
        var sample = Normal() with { LatencyMs = 10, AvailabilityPercent = 100 };
        var prior = Enumerable.Range(1, 100).Select(i => sample with {
            TimestampUtc = Now.AddMinutes(-i), LatencyMs = 90, AvailabilityPercent = 95
        });
        var result = _engine.AnalyzeHistory(sample, prior, Now);
        Assert.Equal(60, result.BaselineSamples);
        Assert.All(result.HistoricalSignals, s => Assert.False(s.IsAnomalous));
    }
}

[Collection("UserManagement")]
public sealed class NetworkIntelligenceApiTests(UserManagementFactory factory)
{
    [Fact]
    public async Task Intelligence_requires_authentication_and_reports_real_persisted_samples()
    {
        using var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/network-intelligence/current")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ViewerToken);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/network-intelligence/towers/{Guid.NewGuid()}")).StatusCode);

        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
                db.CellTowers.Add(new CellTower
                {
                    Id = id, TowerCode = $"TWR-AI-{id:N}", Name = "AI integration test",
                    Region = "Western", Technology = "5G", Status = "Operational",
                    Latitude = 6.9m, Longitude = 79.8m
                });
                for (var i = 0; i <= 15; i++)
                    db.TowerTelemetry.Add(new TowerTelemetry
                    {
                        TowerId = id, TimestampUtc = now.AddMinutes(-i), LatencyMs = i == 0 ? 200m : 25m,
                        PacketLossPercent = 0.2m, DownloadMbps = 100, UploadMbps = 20, RsrpDbm = -85,
                        RsrqDb = -9, SinrDb = 20, NetworkUtilizationPercent = 30,
                        AvailabilityPercent = 99.9m, ConnectedDeviceCount = 50,
                        HealthState = i == 0 ? "Degraded" : "Operational", IsSimulated = true
                    });
                await db.SaveChangesAsync();
            }

            var snapshot = await client.GetFromJsonAsync<IntelligenceSnapshot>("/api/network-intelligence/current");
            Assert.NotNull(snapshot);
            var site = Assert.Single(snapshot.Towers.Where(t => t.TowerId == id));
            Assert.Equal("High", site.RiskLevel);
            Assert.True(site.IsSimulated);
            var detail = await client.GetFromJsonAsync<TowerIntelligenceDetail>($"/api/network-intelligence/towers/{id}");
            Assert.NotNull(detail);
            Assert.Equal(15, detail.BaselineSamples);
            Assert.Equal("Ready", detail.BaselineStatus);
            Assert.Contains(detail.HistoricalSignals, s => s.Metric == "Latency" && s.IsAnomalous);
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
}
