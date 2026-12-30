using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

[Collection("UserManagement")]
public sealed class SettingsTests(UserManagementFactory factory)
{
    private HttpClient Client(string? token = null)
    {
        var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Anonymous_settings_requests_are_rejected()
    {
        using var client = Client();
        foreach (var path in new[] { "/api/settings/session", "/api/settings/system" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Viewer_cannot_read_system_configuration_but_can_read_own_session()
    {
        using var client = Client(factory.ViewerToken);
        using var forbidden = await client.GetAsync("/api/settings/system");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var response = await client.GetAsync("/api/settings/session");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(3, root.EnumerateObject().Count());
        Assert.True(root.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow);
        Assert.True(root.GetProperty("accessTokenLifetimeMinutes").GetDouble() > 0);
        Assert.False(root.TryGetProperty("sessionId", out _));
        Assert.False(root.TryGetProperty("securityStamp", out _));
    }

    [Fact]
    public async Task Session_metadata_is_bound_to_authenticated_claims_not_query_parameters()
    {
        var handler = new JwtSecurityTokenHandler();
        var viewer = handler.ReadJwtToken(factory.ViewerToken);
        var admin = handler.ReadJwtToken(factory.AdministratorToken);
        var viewerId = Guid.Parse(viewer.Claims.Single(c => c.Type == "sid").Value);
        var adminId = Guid.Parse(admin.Claims.Single(c => c.Type == "sid").Value);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
        var expected = await db.AuthSessions.AsNoTracking().SingleAsync(s => s.Id == viewerId);
        var foreign = await db.AuthSessions.AsNoTracking().SingleAsync(s => s.Id == adminId);
        Assert.NotEqual(expected.UserId, foreign.UserId);

        using var client = Client(factory.ViewerToken);
        using var response = await client.GetAsync($"/api/settings/session?userId={foreign.UserId}&sessionId={foreign.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(DateTime.SpecifyKind(expected.CreatedAtUtc, DateTimeKind.Utc), json.RootElement.GetProperty("createdAtUtc").GetDateTime());
        Assert.Equal(DateTime.SpecifyKind(expected.ExpiresAtUtc, DateTimeKind.Utc), json.RootElement.GetProperty("expiresAtUtc").GetDateTime());
    }

    [Fact]
    public async Task Admin_snapshot_contains_effective_options_but_no_secrets()
    {
        using var client = Client(factory.AdministratorToken);
        using var response = await client.GetAsync("/api/settings/system");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        var raw = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;
        Assert.True(root.GetProperty("databaseConnected").GetBoolean());
        Assert.Equal("Development", root.GetProperty("environment").GetString());
        Assert.True(root.GetProperty("localPasswordLoginEnabled").GetBoolean());
        using var scope = factory.Services.CreateScope();
        var monitoring = scope.ServiceProvider.GetRequiredService<NetworkMonitoringOptions>();
        var incidents = scope.ServiceProvider.GetRequiredService<IncidentManagementOptions>();
        var simulation = root.GetProperty("simulation");
        Assert.Equal(monitoring.IntervalSeconds, simulation.GetProperty("intervalSeconds").GetInt32());
        Assert.Equal(monitoring.RetentionDays, simulation.GetProperty("retentionDays").GetInt32());
        Assert.Equal(monitoring.Enabled, simulation.GetProperty("configuredEnabled").GetBoolean());
        Assert.Equal(incidents.Enabled, root.GetProperty("incidentGeneration").GetProperty("effectiveEnabled").GetBoolean());
        Assert.Equal(4, root.GetProperty("riskThresholds").GetArrayLength());
        Assert.False(simulation.TryGetProperty("lastError", out _));
        foreach (var secret in new[] { "signingKey", "connectionString", "passwordHash", "refreshToken", "securityStamp", "tokenHash" })
            Assert.False(raw.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task System_configuration_cannot_be_written_through_settings_endpoint()
    {
        using var client = Client(factory.AdministratorToken);
        using var response = await client.PostAsync("/api/settings/system", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}
