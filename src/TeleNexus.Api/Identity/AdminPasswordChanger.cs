using Microsoft.AspNetCore.Identity;
using TeleNexus.Application.Auth;
using TeleNexus.Infrastructure.Identity;

namespace TeleNexus.Api.Identity;

public static class AdminPasswordChanger
{
    public static async Task ChangeAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        var userManager = services
            .GetRequiredService<UserManager<ApplicationUser>>();

        var email =
            configuration["IdentityBootstrap:Email"];

        var currentPassword =
            configuration["IdentityBootstrap:CurrentPassword"];

        var newPassword =
            configuration["IdentityBootstrap:NewPassword"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(currentPassword) ||
            string.IsNullOrEmpty(newPassword))
        {
            throw new InvalidOperationException(
                "Required password change information is missing.");
        }

        if (currentPassword == newPassword)
        {
            throw new InvalidOperationException(
                "Choose a different password.");
        }

        var user =
            await userManager.FindByEmailAsync(email);

        if (user is null ||
            !await userManager.IsInRoleAsync(
                user,
                RoleNames.SystemAdministrator))
        {
            throw new InvalidOperationException(
                "Administrator account not found.");
        }

        var result =
            await userManager.ChangePasswordAsync(
                user,
                currentPassword,
                newPassword);

        if (!result.Succeeded)
        {
            var errors = string.Join(
                ", ",
                result.Errors.Select(error => error.Code));

            throw new InvalidOperationException(
                $"Password change failed: {errors}");
        }

        Console.WriteLine(
            "Administrator password changed successfully.");
    }
}