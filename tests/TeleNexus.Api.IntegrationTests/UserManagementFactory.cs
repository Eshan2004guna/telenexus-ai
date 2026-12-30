using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;
using TeleNexus.Api.Auth;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;
using Xunit;

namespace TeleNexus.Api.IntegrationTests;

public sealed class UserManagementFactory
    : WebApplicationFactory<Program>,
      IAsyncLifetime
{
    private readonly SqliteConnection _connection =
        new("Data Source=:memory:");

    private readonly string _signingKey =
        Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32));

    public string AdministratorToken { get; private set; } =
        string.Empty;

    public string OperationsManagerToken { get; private set; } = string.Empty;

    public string ViewerToken { get; private set; } =
        string.Empty;

    public string EngineerToken { get; private set; } =
        string.Empty;

    public string SecondEngineerToken
    {
        get;
        private set;
    } = string.Empty;

    public Guid AdministratorId { get; private set; }

    public Guid EngineerId { get; private set; }

    public Guid SecondEngineerId
    {
        get;
        private set;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Supply isolated settings before Program runs, including in CI.
        builder.UseEnvironment("Development");

        builder.ConfigureHostConfiguration(
            configuration =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:TeleNexus"] =
                            "Host=localhost;Database=telenexus_test",

                        ["Jwt:Issuer"] =
                            "TeleNexus.Test",

                        ["Jwt:Audience"] =
                            "TeleNexus.Test.Client",

                        ["Jwt:SigningKey"] =
                            _signingKey,

                        ["NetworkMonitoring:Enabled"] =
                            "false",

                        ["IncidentManagement:Enabled"] =
                            "false"
                    });
            });

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<
                DbContextOptions<TeleNexusDbContext>>();

            services.RemoveAll<
                IDbContextOptionsConfiguration<
                    TeleNexusDbContext>>();

            services.RemoveAll<
                NetworkMonitoringOptions>();

            services.AddSingleton(
                new NetworkMonitoringOptions
                {
                    Enabled = false,
                    IntervalSeconds = 3600
                });

            services.RemoveAll<
                IncidentManagementOptions>();

            services.AddSingleton(
                new IncidentManagementOptions
                {
                    Enabled = false,
                    IntervalSeconds = 3600
                });

            _connection.Open();

            services.AddDbContext<TeleNexusDbContext>(
                options => options.UseSqlite(_connection));
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<
                RoleManager<IdentityRole<Guid>>>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<TeleNexusDbContext>();

        await dbContext.Database.EnsureCreatedAsync();

        var jwtTokenService = scope.ServiceProvider
            .GetRequiredService<JwtTokenService>();

        foreach (var roleName in new[]
                 {
                     RoleNames.SystemAdministrator,
                     RoleNames.NocOperator,
                     RoleNames.NetworkEngineer,
                     RoleNames.OperationsManager,
                     RoleNames.Viewer
                 })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(
                    new IdentityRole<Guid>
                    {
                        Id = Guid.NewGuid(),
                        Name = roleName
                    });
            }
        }

        var administrator = await CreateUserAsync(
            userManager,
            RoleNames.SystemAdministrator,
            "administrator.test@telenexus.example");

        var operationsManager = await CreateUserAsync(
            userManager,
            RoleNames.OperationsManager,
            "operations.manager.test@telenexus.example");

        var viewer = await CreateUserAsync(
            userManager,
            RoleNames.Viewer,
            "viewer.test@telenexus.example");

        var engineer = await CreateUserAsync(
            userManager,
            RoleNames.NetworkEngineer,
            "engineer.test@telenexus.example");

        var secondEngineer =
            await CreateUserAsync(
                userManager,
                RoleNames.NetworkEngineer,
                "engineer.second.test@telenexus.example");

        AdministratorId = administrator.Id;

        EngineerId = engineer.Id;

        SecondEngineerId =
            secondEngineer.Id;

        var administratorSession =
            await CreateSessionAsync(
                dbContext,
                administrator);

        var viewerSession =
            await CreateSessionAsync(
                dbContext,
                viewer);

        var engineerSession =
            await CreateSessionAsync(
                dbContext,
                engineer);

        var secondEngineerSession =
            await CreateSessionAsync(
                dbContext,
                secondEngineer);

        var managerSession = await CreateSessionAsync(dbContext, operationsManager);
        OperationsManagerToken = jwtTokenService.Create(
            operationsManager,
            await userManager.GetRolesAsync(operationsManager),
            managerSession,
            DateTime.UtcNow.AddMinutes(15)).Token;

        AdministratorToken = jwtTokenService.Create(
            administrator,
            await userManager.GetRolesAsync(administrator),
            administratorSession,
            DateTime.UtcNow.AddMinutes(15)).Token;

        ViewerToken = jwtTokenService.Create(
            viewer,
            await userManager.GetRolesAsync(viewer),
            viewerSession,
            DateTime.UtcNow.AddMinutes(15)).Token;

        EngineerToken = jwtTokenService.Create(
            engineer,
            await userManager.GetRolesAsync(engineer),
            engineerSession,
            DateTime.UtcNow.AddMinutes(15)).Token;

        SecondEngineerToken =
            jwtTokenService.Create(
                secondEngineer,
                await userManager.GetRolesAsync(
                    secondEngineer),
                secondEngineerSession,
                DateTime.UtcNow.AddMinutes(15)).Token;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();

        await _connection.DisposeAsync();
    }

    private static async Task<ApplicationUser>
        CreateUserAsync(
            UserManager<ApplicationUser> userManager,
            string role,
            string email)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = $"Test {role}",
            IsActive = true,
            EmailConfirmed = true,
            LockoutEnabled = true,
            TwoFactorEnabled = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        var password =
            $"Aa1!{Guid.NewGuid():N}";

        var createResult =
            await userManager.CreateAsync(
                user,
                password);

        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to create test user.");
        }

        var roleResult =
            await userManager.AddToRoleAsync(
                user,
                role);

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to assign test role.");
        }

        return user;
    }

    private static async Task<Guid> CreateSessionAsync(
        TeleNexusDbContext dbContext,
        ApplicationUser user)
    {
        var session = new AuthSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SecurityStamp =
                user.SecurityStamp ?? string.Empty,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            RevokedAtUtc = null,
            Version = Guid.NewGuid()
        };

        dbContext.AuthSessions.Add(session);

        await dbContext.SaveChangesAsync();

        return session.Id;
    }
}
