using Microsoft.AspNetCore.Identity;
using TeleNexus.Application.Auth;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Identity;

public static class RbacTestUserSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var userManager =
            services.GetRequiredService<
                UserManager<ApplicationUser>>();

        var roleManager =
            services.GetRequiredService<
                RoleManager<IdentityRole<Guid>>>();

        var dbContext =
            services.GetRequiredService<
                TeleNexusDbContext>();

        var engineerPassword =
            configuration["RbacTestUsers:EngineerPassword"];

        var viewerPassword =
            configuration["RbacTestUsers:ViewerPassword"];

        if (string.IsNullOrWhiteSpace(engineerPassword) ||
            string.IsNullOrWhiteSpace(viewerPassword))
        {
            throw new InvalidOperationException(
                "Both test account passwords are required.");
        }

        if (engineerPassword == viewerPassword)
        {
            throw new InvalidOperationException(
                "Test accounts must use different passwords.");
        }

        var definitions = new[]
        {
            new
            {
                Email = "engineer.test@telenexus.example",
                DisplayName = "Test Network Engineer",
                Role = RoleNames.NetworkEngineer,
                Password = engineerPassword
            },

            new
            {
                Email = "viewer.test@telenexus.example",
                DisplayName = "Test Viewer",
                Role = RoleNames.Viewer,
                Password = viewerPassword
            }
        };

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync();

        var results = new List<string>();

        foreach (var definition in definitions)
        {
            if (!await roleManager.RoleExistsAsync(
                definition.Role))
            {
                throw new InvalidOperationException(
                    $"Required role does not exist: {definition.Role}");
            }

            var existingUser =
                await userManager.FindByEmailAsync(
                    definition.Email);

            if (existingUser is not null)
            {
                var existingRoles =
                    await userManager.GetRolesAsync(
                        existingUser);

                if (!existingUser.IsActive ||
                    existingUser.TwoFactorEnabled ||
                    existingRoles.Count != 1 ||
                    !existingRoles.Contains(definition.Role))
                {
                    throw new InvalidOperationException(
                        "Existing test account has unexpected configuration.");
                }

                results.Add(
                    $"EXISTS: {definition.Email} ({definition.Role})");

                continue;
            }

            var user = new ApplicationUser
            {
                UserName = definition.Email,
                Email = definition.Email,
                DisplayName = definition.DisplayName,
                IsActive = true,
                EmailConfirmed = true,
                LockoutEnabled = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            var createResult =
                await userManager.CreateAsync(
                    user,
                    definition.Password);

            if (!createResult.Succeeded)
            {
                var errors = string.Join(
                    ", ",
                    createResult.Errors.Select(
                        error => error.Code));

                throw new InvalidOperationException(
                    $"Test account creation failed: {errors}");
            }

            var roleResult =
                await userManager.AddToRoleAsync(
                    user,
                    definition.Role);

            if (!roleResult.Succeeded)
            {
                var errors = string.Join(
                    ", ",
                    roleResult.Errors.Select(
                        error => error.Code));

                throw new InvalidOperationException(
                    $"Test role assignment failed: {errors}");
            }

            results.Add(
                $"CREATED: {definition.Email} ({definition.Role})");
        }

        await transaction.CommitAsync();

        foreach (var result in results)
        {
            Console.WriteLine(result);
        }

        Console.WriteLine(
            "RBAC test accounts seeded successfully.");
    }
}