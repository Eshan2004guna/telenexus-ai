using Microsoft.AspNetCore.Identity;
using TeleNexus.Application.Auth;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Identity;

public static class IdentitySeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var roleManager = services
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        var userManager = services
            .GetRequiredService<UserManager<ApplicationUser>>();

        var dbContext = services
            .GetRequiredService<TeleNexusDbContext>();

        var email = configuration["IdentityBootstrap:Email"]?.Trim();

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new InvalidOperationException(
                "Administrator email is missing.");
        }

        string[] roles =
        [
            RoleNames.SystemAdministrator,
            RoleNames.NocOperator,
            RoleNames.NetworkEngineer,
            RoleNames.OperationsManager,
            RoleNames.Viewer
        ];

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync();

        foreach (var roleName in roles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var role = new IdentityRole<Guid>
                {
                    Id = Guid.NewGuid(),
                    Name = roleName
                };

                EnsureSucceeded(
                    await roleManager.CreateAsync(role),
                    $"Create role {roleName}");
            }
        }

        var administrator =
            await userManager.FindByEmailAsync(email);

        if (administrator is not null)
        {
            if (!await userManager.IsInRoleAsync(
                    administrator,
                    RoleNames.SystemAdministrator))
            {
                throw new InvalidOperationException(
                    "Existing account is not an administrator. " +
                    "Automatic privilege elevation is not allowed.");
            }

            await transaction.CommitAsync();

            Console.WriteLine(
                "Identity already initialized. No duplicate account created.");

            return;
        }

        var existingAdministrators =
            await userManager.GetUsersInRoleAsync(
                RoleNames.SystemAdministrator);

        if (existingAdministrators.Count > 0)
        {
            throw new InvalidOperationException(
                "An administrator already exists.");
        }

        var password =
            configuration["IdentityBootstrap:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Administrator password is missing.");
        }

        administrator = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = "System Administrator",
            IsActive = true,
            LockoutEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        EnsureSucceeded(
            await userManager.CreateAsync(
                administrator,
                password),
            "Create administrator");

        EnsureSucceeded(
            await userManager.AddToRoleAsync(
                administrator,
                RoleNames.SystemAdministrator),
            "Assign administrator role");

        await transaction.CommitAsync();

        Console.WriteLine("All system roles initialized.");
        Console.WriteLine("Administrator account created.");
        Console.WriteLine("Identity seeding completed.");
    }

    private static void EnsureSucceeded(
        IdentityResult result,
        string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(
                ", ",
                result.Errors.Select(error => error.Code));

            throw new InvalidOperationException(
                $"{operation} failed: {errors}");
        }
    }
}