using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Users;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

public sealed class UserManagementApiTests
    : IClassFixture<UserManagementFactory>
{
    private readonly UserManagementFactory _factory;

    public UserManagementApiTests(
        UserManagementFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Directory_requires_authentication()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/users");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Directory_rejects_non_administrator()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.ViewerToken);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Administrator_can_list_users()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        var response = await client.GetAsync("/api/users");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var page =
            await response.Content.ReadFromJsonAsync<
                UserDirectoryPage>();

        Assert.NotNull(page);
        Assert.Contains(
            page.Items,
            item =>
                item.Id == _factory.AdministratorId);
    }

    [Fact]
    public async Task Administrator_can_create_and_reset_user()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        var email =
            $"created-{Guid.NewGuid():N}@telenexus.example";

        var createResponse =
            await client.PostAsJsonAsync(
                "/api/users",
                new CreateUserRequest
                {
                    Email = email,
                    DisplayName = "Created Integration User",
                    Password =
                        $"Aa1!{Guid.NewGuid():N}",
                    Roles =
                    [
                        "Viewer"
                    ]
                });

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        var created =
            await createResponse.Content.ReadFromJsonAsync<
                UserDirectoryItem>();

        Assert.NotNull(created);

        var resetResponse =
            await client.PostAsJsonAsync(
                $"/api/users/{created.Id}/password-reset",
                new ResetUserPasswordRequest
                {
                    NewPassword =
                        $"Bb2@{Guid.NewGuid():N}"
                });

        Assert.Equal(
            HttpStatusCode.NoContent,
            resetResponse.StatusCode);
    }

    [Fact]
    public async Task Self_deactivation_is_protected()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        var response =
            await client.PatchAsJsonAsync(
                $"/api/users/{_factory.AdministratorId}/active",
                new SetUserActiveRequest
                {
                    IsActive = false
                });

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task Administrator_can_revoke_target_session()
    {
        using var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        var email =
            $"session-{Guid.NewGuid():N}@telenexus.example";

        var createResponse =
            await client.PostAsJsonAsync(
                "/api/users",
                new CreateUserRequest
                {
                    Email = email,
                    DisplayName = "Session Integration User",
                    Password =
                        $"Aa1!{Guid.NewGuid():N}",
                    Roles =
                    [
                        "Viewer"
                    ]
                });

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        var created =
            await createResponse.Content.ReadFromJsonAsync<
                UserDirectoryItem>();

        Assert.NotNull(created);

        Guid sessionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<
                    UserManager<ApplicationUser>>();

            var dbContext = scope.ServiceProvider
                .GetRequiredService<TeleNexusDbContext>();

            var target =
                await userManager.FindByIdAsync(
                    created.Id.ToString());

            Assert.NotNull(target);

            sessionId = Guid.NewGuid();

            dbContext.AuthSessions.Add(
                new AuthSession
                {
                    Id = sessionId,
                    UserId = target.Id,
                    SecurityStamp =
                        target.SecurityStamp ??
                        string.Empty,
                    CreatedAtUtc = DateTime.UtcNow,
                    ExpiresAtUtc =
                        DateTime.UtcNow.AddMinutes(15),
                    RevokedAtUtc = null,
                    Version = Guid.NewGuid()
                });

            await dbContext.SaveChangesAsync();
        }

        var response =
            await client.DeleteAsync(
                $"/api/users/{created.Id}/sessions/{sessionId}");

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        using var verifyScope =
            _factory.Services.CreateScope();

        var verifyContext = verifyScope.ServiceProvider
            .GetRequiredService<TeleNexusDbContext>();

        var session =
            await verifyContext.AuthSessions.FindAsync(
                sessionId);

        Assert.NotNull(session);
        Assert.NotNull(session.RevokedAtUtc);
    }

    [Fact]
    public async Task Revoked_session_rejects_access_and_refresh_tokens()
    {
        using var adminClient = _factory.CreateClient();

        adminClient.Timeout =
            TimeSpan.FromSeconds(5);

        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                _factory.AdministratorToken);

        using var targetClient = _factory.CreateClient();

        targetClient.Timeout =
            TimeSpan.FromSeconds(5);

        var email =
            $"revoked-session-{Guid.NewGuid():N}" +
            "@telenexus.example";

        var password =
            $"Aa1!{Guid.NewGuid():N}";

        UserDirectoryItem? created = null;

        try
        {
            var createResponse =
                await adminClient.PostAsJsonAsync(
                    "/api/users",
                    new CreateUserRequest
                    {
                        Email = email,
                        DisplayName =
                            "Revoked Session Integration User",
                        Password = password,
                        Roles =
                        [
                            "Viewer"
                        ]
                    });

            Assert.Equal(
                HttpStatusCode.Created,
                createResponse.StatusCode);

            created =
                await createResponse.Content
                    .ReadFromJsonAsync<
                        UserDirectoryItem>();

            Assert.NotNull(created);

            var loginResponse =
                await targetClient.PostAsJsonAsync(
                    "/api/auth/login",
                    new LoginRequest
                    {
                        Email = email,
                        Password = password
                    });

            Assert.Equal(
                HttpStatusCode.OK,
                loginResponse.StatusCode);

            var login =
                await loginResponse.Content
                    .ReadFromJsonAsync<LoginResponse>();

            Assert.NotNull(login);

            targetClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    login.AccessToken);

            var initialAccessResponse =
                await targetClient.GetAsync(
                    "/api/auth/me");

            Assert.Equal(
                HttpStatusCode.OK,
                initialAccessResponse.StatusCode);

            var revokeResponse =
                await adminClient.DeleteAsync(
                    $"/api/users/{created.Id}/sessions/" +
                    login.SessionId);

            Assert.Equal(
                HttpStatusCode.NoContent,
                revokeResponse.StatusCode);

            var revokedAccessResponse =
                await targetClient.GetAsync(
                    "/api/auth/me");

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                revokedAccessResponse.StatusCode);

            targetClient.DefaultRequestHeaders.Authorization =
                null;

            var revokedRefreshResponse =
                await targetClient.PostAsJsonAsync(
                    "/api/auth/refresh",
                    new RefreshRequest
                    {
                        RefreshToken =
                            login.RefreshToken
                    });

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                revokedRefreshResponse.StatusCode);
        }
        finally
        {
            if (created is not null)
            {
                await CleanupTemporaryUserAsync(
                    created.Id);
            }
        }
    }

    private async Task CleanupTemporaryUserAsync(
        Guid userId)
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<TeleNexusDbContext>();

        var auditEntries = await dbContext.AuditLogEntries
            .Where(entry =>
                entry.TargetUserId == userId)
            .ToListAsync();

        dbContext.AuditLogEntries.RemoveRange(
            auditEntries);

        var user = await dbContext.Users
            .SingleOrDefaultAsync(
                item => item.Id == userId);

        if (user is not null)
        {
            dbContext.Users.Remove(user);
        }

        await dbContext.SaveChangesAsync();
    }
}
