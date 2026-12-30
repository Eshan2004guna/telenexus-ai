using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using TeleNexus.Api.Auth;
using TeleNexus.Api.Identity;
using TeleNexus.Api.Incidents;
using TeleNexus.Api.NetworkMonitoring;

using TeleNexus.Application.Auth;
using TeleNexus.Application.Copilot;
using TeleNexus.Application.Reporting;
using TeleNexus.Application.CellTowers;
using TeleNexus.Application.Incidents;
using TeleNexus.Application.Intelligence;
using TeleNexus.Application.Forecasting;
using TeleNexus.Application.NetworkMonitoring;
using TeleNexus.Application.Users;

using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Incidents;
using TeleNexus.Infrastructure.NetworkMonitoring;
using TeleNexus.Infrastructure.Persistence;
using TeleNexus.Infrastructure.Repositories;
using TeleNexus.Infrastructure.Reporting;

// Detect identity bootstrap mode.

var seedIdentity = args.Contains(
    "--seed-identity",
    StringComparer.OrdinalIgnoreCase);

var hostArgs = args
    .Where(arg => !string.Equals(
        arg,
        "--seed-identity",
        StringComparison.OrdinalIgnoreCase))
    .ToArray();

var builder = WebApplication.CreateBuilder(hostArgs);

// =====================================================
// 1. Controllers and OpenAPI
// =====================================================

builder.Services.AddControllers();

builder.Services.AddOpenApi();

// =====================================================
// 2. PostgreSQL Database
// =====================================================

var connectionString = builder.Configuration
    .GetConnectionString("TeleNexus")
    ?? throw new InvalidOperationException(
        "TeleNexus database connection string is missing.");

builder.Services.AddDbContext<TeleNexusDbContext>(
    options => options.UseNpgsql(connectionString));

// =====================================================
// 3. ASP.NET Core Identity
// =====================================================

builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;

    // Password security configuration

    options.Password.RequiredLength = 15;

    options.Password.RequireDigit = true;

    options.Password.RequireUppercase = true;

    options.Password.RequireLowercase = true;

    options.Password.RequireNonAlphanumeric = true;

    // Account lockout configuration

    options.Lockout.AllowedForNewUsers = true;

    options.Lockout.MaxFailedAccessAttempts = 5;

    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(5);
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<TeleNexusDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

// =====================================================
// 4. Authentication Services
// =====================================================

var jwtSettings = JwtSettings.Load(
    builder.Configuration);

builder.Services.AddSingleton(jwtSettings);

builder.Services.AddSingleton<JwtTokenService>();

builder.Services.AddScoped<AuthService>();

builder.Services.AddScoped<RefreshTokenService>();

builder.Services.AddScoped<SessionValidationService>();

// =====================================================
// 5. JWT Authentication
// =====================================================

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.IncludeErrorDetails = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,

                ValidIssuer = jwtSettings.Issuer,

                ValidateAudience = true,

                ValidAudience = jwtSettings.Audience,

                ValidateIssuerSigningKey = true,

                IssuerSigningKey =
                    jwtSettings.SigningKey,

                RequireSignedTokens = true,

                RequireExpirationTime = true,

                ValidateLifetime = true,

                ValidAlgorithms = new[]
                {
                    SecurityAlgorithms.HmacSha256
                },

                ClockSkew =
                    TimeSpan.FromSeconds(30),

                NameClaimType = "name",

                RoleClaimType = "role"
            };

        // Validate the database session
        // after JWT validation.

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var sessionValidator =
                    context.HttpContext.RequestServices
                        .GetRequiredService<
                            SessionValidationService>();

                var isValid =
                    await sessionValidator.IsValidAsync(
                        context.Principal,
                        context.HttpContext.RequestAborted);

                if (!isValid)
                {
                    context.Fail(
                        "Invalid authentication session.");
                }
            }
        };
    });

// =====================================================
// 6. Role-Based Access Control (RBAC)
// =====================================================

builder.Services.AddAuthorization(options =>
{
    // All five roles can view cell towers.

    options.AddPolicy(
        AuthorizationPolicyNames.TowersRead,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.NetworkEngineer,
                RoleNames.OperationsManager,
                RoleNames.Viewer));

    // Administrators and engineers
    // can create and update towers.

    options.AddPolicy(
        AuthorizationPolicyNames.TowersWrite,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NetworkEngineer));

    // Only administrators can delete towers.

    options.AddPolicy(
        AuthorizationPolicyNames.TowersDelete,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator));

    // Only system administrators
    // can access the user directory.

    options.AddPolicy(
        AuthorizationPolicyNames.UsersRead,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator));

    options.AddPolicy(
        AuthorizationPolicyNames
            .NetworkMonitoringControl,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator));

    options.AddPolicy(
        AuthorizationPolicyNames.IncidentsRead,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.NetworkEngineer,
                RoleNames.OperationsManager,
                RoleNames.Viewer));

    options.AddPolicy(
        AuthorizationPolicyNames.IncidentsWrite,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.NetworkEngineer,
                RoleNames.OperationsManager));

    options.AddPolicy(
        AuthorizationPolicyNames
            .IncidentManagementControl,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator));

    options.AddPolicy(
        AuthorizationPolicyNames.WorkOrdersRead,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.NetworkEngineer,
                RoleNames.OperationsManager,
                RoleNames.Viewer));

    options.AddPolicy(
        AuthorizationPolicyNames.WorkOrdersManage,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.OperationsManager));

    options.AddPolicy(
        AuthorizationPolicyNames.WorkOrdersUpdate,
        policy => policy
            .RequireAuthenticatedUser()
            .RequireRole(
                RoleNames.SystemAdministrator,
                RoleNames.NocOperator,
                RoleNames.NetworkEngineer,
                RoleNames.OperationsManager));
});

// =====================================================
// 7. Application and Infrastructure Services
// =====================================================

// Cell Tower Management

builder.Services.AddScoped<
    ICellTowerRepository,
    CellTowerRepository>();

builder.Services.AddScoped<CellTowerService>();

// User Directory Management

builder.Services.AddScoped<
    IUserDirectory,
    UserDirectory>();

// Network Monitoring and Telemetry

var networkMonitoringOptions =
    builder.Configuration
        .GetSection(
            NetworkMonitoringOptions.SectionName)
        .Get<NetworkMonitoringOptions>()
    ?? new NetworkMonitoringOptions();

builder.Services.AddSingleton(
    networkMonitoringOptions);

builder.Services.AddSingleton<
    NetworkTelemetryGenerator>();

builder.Services.AddScoped<
    INetworkMonitoringRepository,
    NetworkMonitoringRepository>();

builder.Services.AddScoped<
    INetworkMonitoringService,
    NetworkMonitoringService>();

builder.Services.AddSingleton<
    NetworkSimulationCoordinator>();

builder.Services.AddHostedService<
    NetworkSimulationBackgroundService>();

// Incident and Work Order Management

var incidentManagementOptions =
    builder.Configuration
        .GetSection(
            IncidentManagementOptions.SectionName)
        .Get<IncidentManagementOptions>()
    ?? new IncidentManagementOptions();

builder.Services.AddSingleton(
    incidentManagementOptions);

builder.Services.AddSingleton<NetworkIntelligenceEngine>();
builder.Services.AddScoped<NetworkIntelligenceService>();
builder.Services.AddSingleton<ForecastEngine>();
builder.Services.AddSingleton<ForecastWorkspaceState>();
builder.Services.AddScoped<ForecastWorkspaceService>();
builder.Services.AddScoped<NetworkCopilotService>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddScoped<OperationsReportService>();

builder.Services.AddScoped<
    IIncidentManagementRepository,
    IncidentManagementRepository>();

builder.Services.AddScoped<
    IIncidentManagementService,
    IncidentManagementService>();

builder.Services.AddHostedService<
    IncidentGenerationBackgroundService>();

// =====================================================
// 8. Build Application
// =====================================================

var app = builder.Build();

// =====================================================
// 9. Development Identity Bootstrap
// =====================================================

if (seedIdentity)
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Identity bootstrap is restricted to Development.");
    }

    await using var scope =
        app.Services.CreateAsyncScope();

    var bootstrapAction =
        app.Configuration["IdentityBootstrap:Action"];

    if (bootstrapAction == "change-password")
    {
        await AdminPasswordChanger.ChangeAsync(
            scope.ServiceProvider,
            app.Configuration);
    }
    else if (
        bootstrapAction == "seed-rbac-test-users")
    {
        await RbacTestUserSeeder.SeedAsync(
            scope.ServiceProvider,
            app.Configuration);
    }
    else
    {
        await IdentitySeeder.SeedAsync(
            scope.ServiceProvider,
            app.Configuration);
    }

    return;
}

// =====================================================
// 10. HTTP Middleware Pipeline
// =====================================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;