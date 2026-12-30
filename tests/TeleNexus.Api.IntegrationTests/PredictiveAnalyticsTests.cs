using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TeleNexus.Application.Forecasting;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

public sealed class ForecastEngineTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
    private readonly ForecastEngine _engine = new(new IncidentManagementOptions(), new NetworkMonitoringOptions());

    [Fact]
    public void Scenario_trains_evaluates_and_forecasts_deterministically()
    {
        var first = _engine.Run(ForecastScenario.Generate(Now), "Scenario", Now);
        var second = _engine.Run(ForecastScenario.Generate(Now), "Scenario", Now);
        Assert.Equal("Ready", first.Status);
        Assert.Equal("Scenario", first.Source);
        Assert.Equal(12, first.Sites);
        Assert.True(first.TrainingPositive > 0 && first.TrainingPositive < first.TrainingRows);
        Assert.True(first.TestPositive > 0 && first.TestPositive < first.TestRows);
        Assert.True(first.PurgedRows > 0);
        Assert.NotNull(first.SplitUtc);
        Assert.NotNull(first.ModelMetrics);
        Assert.NotNull(first.PersistenceMetrics);
        var m = first.ModelMetrics;
        Assert.Equal(first.TestRows, m.TruePositive + m.TrueNegative + m.FalsePositive + m.FalseNegative);
        Assert.Equal(first.ModelMetrics, second.ModelMetrics);
        Assert.Equal(first.PersistenceMetrics, second.PersistenceMetrics);
        Assert.Equal(12, first.Forecasts.Count);
        Assert.All(first.Forecasts, f =>
        {
            Assert.InRange(f.Score, 0d, 100d);
            Assert.Equal(f.ObservedAtUtc.AddHours(1), f.ForecastAtUtc);
            Assert.Equal(3, f.Drivers.Count);
        });
        Assert.Equal(first.Forecasts.Select(f => f.Score), second.Forecasts.Select(f => f.Score));
    }

    [Fact]
    public void Short_history_does_not_fabricate_metrics_or_forecasts()
    {
        var history = ForecastScenario.Generate(Now).Where(s => s.TimestampUtc >= Now.AddMinutes(-45));
        var result = _engine.Run(history, "Telemetry", Now);
        Assert.Equal("Collecting", result.Status);
        Assert.Null(result.ModelMetrics);
        Assert.Empty(result.Forecasts);
    }

    [Fact]
    public void Real_records_are_excluded_from_simulation_model()
    {
        var real = ForecastScenario.Generate(Now).Select(s => s with { IsSimulated = false });
        var result = _engine.Run(real, "Telemetry", Now);
        Assert.Equal(0, result.Sites);
        Assert.Equal(0, result.SampleCount);
        Assert.Equal("Collecting", result.Status);
    }

    [Fact]
    public void Stale_latest_samples_have_no_forward_forecast()
    {
        var old = ForecastScenario.Generate(Now.AddMinutes(-30));
        var result = _engine.Run(old, "Telemetry", Now);
        Assert.Equal("Ready", result.Status);
        Assert.NotNull(result.ModelMetrics);
        Assert.Empty(result.Forecasts);
    }

    [Fact]
    public void Metrics_match_known_confusion_matrix_and_handle_no_predictions()
    {
        var result = ForecastEngine.Metrics(
            new[] { true, true, false, false }, new[] { true, false, true, false });
        Assert.Equal(1, result.TruePositive);
        Assert.Equal(1, result.TrueNegative);
        Assert.Equal(1, result.FalsePositive);
        Assert.Equal(1, result.FalseNegative);
        Assert.Equal(0.5, result.Accuracy);
        Assert.Equal<double?>(0.5, result.Precision);
        Assert.Equal(0.5, result.Recall);
        Assert.Equal(0.5, result.F1);
        var none = ForecastEngine.Metrics(new[] { true, false }, new[] { false, false });
        Assert.Null(none.Precision);
        Assert.Equal(0d, none.F1);
    }

    [Fact]
    public void Concurrent_runs_are_blocked_and_results_are_kept_separate()
    {
        var state = new ForecastWorkspaceState();
        Assert.True(state.TryStart());
        Assert.False(state.TryStart());
        Assert.True(state.Read().IsTraining);
        var report = _engine.Run([], "Scenario", Now);
        state.Complete(report);
        Assert.False(state.Read().IsTraining);
        Assert.Null(state.Read().Telemetry);
        Assert.Same(report, state.Read().Scenario);
        Assert.True(state.TryStart());
        state.Complete(null);
        Assert.Same(report, state.Read().Scenario);
    }
}

[Collection("UserManagement")]
public sealed class PredictiveAnalyticsApiTests(UserManagementFactory factory)
{
    [Fact]
    public async Task Benchmark_requires_admin_and_is_visible_to_authenticated_viewers()
    {
        using var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(25);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/predictive-analytics")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ViewerToken);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync("/api/predictive-analytics/benchmark", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync("/api/predictive-analytics/train", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.AdministratorToken);
        var response = await client.PostAsync("/api/predictive-analytics/benchmark", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ForecastReport>();
        Assert.NotNull(result);
        Assert.Equal("Ready", result.Status);
        Assert.Equal("Scenario", result.Source);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.ViewerToken);
        var workspace = await client.GetFromJsonAsync<ForecastWorkspace>("/api/predictive-analytics");
        Assert.NotNull(workspace);
        Assert.Equal("Scenario", workspace.Scenario?.Source);
        Assert.False(workspace.IsTraining);
    }
}
