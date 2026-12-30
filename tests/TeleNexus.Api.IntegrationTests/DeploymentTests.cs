using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TeleNexus.Application.Auth;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

public sealed class DeploymentTests
{
    private sealed class ProductionFactory(bool enableLogin) : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");

        protected override IHost CreateHost(IHostBuilder builder)
        {
            // Supply settings before the minimal-hosting Program reads them.
            builder.UseEnvironment("Production");
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:TeleNexus"] = "Host=localhost;Database=unused",
                    ["Jwt:Issuer"] = "TeleNexus.ReleaseTest",
                    ["Jwt:Audience"] = "TeleNexus.ReleaseTest.Web",
                    ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                    ["AllowedHosts"] = "example.test;localhost",
                    ["Authentication:AllowLocalPasswordLogin"] = enableLogin.ToString(),
                    ["Deployment:EnableHsts"] = "true",
                    ["Deployment:TrustedProxy"] = "",
                    ["NetworkMonitoring:Enabled"] = "false",
                    ["IncidentManagement:Enabled"] = "false"
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeleNexusDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeleNexusDbContext>>();
                _connection.Open();
                services.AddDbContext<TeleNexusDbContext>(options => options.UseSqlite(_connection));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _connection.Dispose();
        }
    }

    private static HttpClient Client(ProductionFactory factory, bool https = true)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(https ? "https://example.test" : "http://example.test"),
            AllowAutoRedirect = false
        });
        client.Timeout = TimeSpan.FromSeconds(15);
        return client;
    }

    [Fact]
    public async Task Production_rejects_plaintext_even_with_untrusted_forwarded_proto()
    {
        using var factory = new ProductionFactory(true);
        using var client = Client(factory, https: false);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        using var response = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("HTTPS is required", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Production_has_security_headers_and_no_api_cache()
    {
        using var factory = new ProductionFactory(false);
        using var client = Client(factory);
        using var response = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("max-age=2592000", response.Headers.GetValues("Strict-Transport-Security").Single());
        Assert.True(response.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public async Task Production_password_login_and_refresh_are_disabled_by_default()
    {
        using var factory = new ProductionFactory(false);
        using var client = Client(factory);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "unused@telenexus.example",
            password = "UnusedTestPassword1!"
        });
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
        using var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = new string('0', 64) });
        Assert.Equal(HttpStatusCode.NotFound, refresh.StatusCode);
    }

    [Fact]
    public async Task Production_login_requires_explicit_opt_in_and_supports_session_lifecycle_over_https()
    {
        using var factory = new ProductionFactory(true);
        using var client = Client(factory);
        var email = $"release-{Guid.NewGuid():N}@telenexus.example";
        var password = $"Aa1!{Guid.NewGuid():N}";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TeleNexusDbContext>();
            await db.Database.EnsureCreatedAsync();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = RoleNames.Viewer })).Succeeded);
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(), Email = email, UserName = email, DisplayName = "Release test viewer",
                IsActive = true, EmailConfirmed = true, LockoutEnabled = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, RoleNames.Viewer)).Succeeded);
        }

        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var initial = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var oldRefresh = initial.RootElement.GetProperty("refreshToken").GetString()!;
        using var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = oldRefresh });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        using var next = JsonDocument.Parse(await rotated.Content.ReadAsStringAsync());
        var refresh = next.RootElement.GetProperty("refreshToken").GetString()!;
        Assert.NotEqual(oldRefresh, refresh);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", next.RootElement.GetProperty("accessToken").GetString());
        using var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var revoked = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task Production_authentication_requests_are_rate_limited()
    {
        using var factory = new ProductionFactory(false);
        using var client = Client(factory);
        // Invalid model bodies do not touch the database or a real account.
        for (var i = 0; i < 30; i++)
        {
            using var attempt = await client.PostAsJsonAsync("/api/auth/login", new Dictionary<string, string>());
            Assert.Equal(HttpStatusCode.BadRequest, attempt.StatusCode);
        }
        using var limited = await client.PostAsJsonAsync("/api/auth/login", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }
}
