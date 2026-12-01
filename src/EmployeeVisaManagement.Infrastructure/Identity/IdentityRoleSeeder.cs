using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Identity;

public static class IdentityRoleSeeder
{
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("EmployeeVisaManagement.Identity.RoleSeeder");

        foreach (var roleName in new[]
                 {
                     IdentityRoleNames.AdminHr,
                     IdentityRoleNames.Hr,
                     IdentityRoleNames.PendingApproval
                 })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                    throw new InvalidOperationException(
                        $"Could not create role '{roleName}': {string.Join(", ", result.Errors.Select(error => error.Code))}");
            }
        }

        var configuredAdminIdList = configuration.GetSection("AdminHr:UserIds")
            .Get<string[]>() ?? [];
        configuredAdminIdList = configuredAdminIdList
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToArray();
        var users = await userManager.Users.ToListAsync(cancellationToken);
        var primaryAdminExists = await userManager.Users.AnyAsync(user => user.IsPrimaryAdminHr, cancellationToken);
        var adminIds = !primaryAdminExists
            ? configuredAdminIdList.ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        var primaryAdminId = !primaryAdminExists ? configuredAdminIdList.FirstOrDefault() : null;

        foreach (var user in users)
        {
            var currentRoles = await userManager.GetRolesAsync(user);
            if (adminIds.Contains(user.Id))
            {
                if (user.Id == primaryAdminId && !user.IsPrimaryAdminHr)
                {
                    user.IsPrimaryAdminHr = true;
                    var primaryUpdate = await userManager.UpdateAsync(user);
                    if (!primaryUpdate.Succeeded)
                        throw new InvalidOperationException(
                            $"Could not designate user '{user.Id}' as the primary Admin HR.");
                }

                if (!currentRoles.Contains(IdentityRoleNames.AdminHr))
                {
                    var addAdminResult = await userManager.AddToRoleAsync(user, IdentityRoleNames.AdminHr);
                    if (!addAdminResult.Succeeded)
                        throw new InvalidOperationException(
                            $"Could not assign role '{IdentityRoleNames.AdminHr}' to user '{user.Id}'.");
                }

                if (currentRoles.Contains(IdentityRoleNames.Hr))
                {
                    var removeHrResult = await userManager.RemoveFromRoleAsync(user, IdentityRoleNames.Hr);
                    if (!removeHrResult.Succeeded)
                        throw new InvalidOperationException(
                            $"Could not remove role '{IdentityRoleNames.Hr}' from user '{user.Id}'.");
                }

                if (currentRoles.Contains(IdentityRoleNames.PendingApproval))
                {
                    var approveResult = await userManager.RemoveFromRoleAsync(
                        user, IdentityRoleNames.PendingApproval);
                    if (!approveResult.Succeeded)
                        throw new InvalidOperationException(
                            $"Could not approve configured Admin HR user '{user.Id}'.");
                }
            }
            else if (currentRoles.Count == 0)
            {
                var addHrResult = await userManager.AddToRoleAsync(user, IdentityRoleNames.Hr);
                if (!addHrResult.Succeeded)
                    throw new InvalidOperationException(
                        $"Could not assign role '{IdentityRoleNames.Hr}' to user '{user.Id}'.");
            }
        }

        var missingAdminIds = adminIds.Except(users.Select(user => user.Id)).ToArray();
        if (missingAdminIds.Length > 0)
            logger.LogWarning(
                "{EventName} found {MissingConfiguredAdminCount} configured Admin HR user IDs that do not exist",
                "Identity.Roles.AdminHrUserMissing", missingAdminIds.Length);

        var adminCount = (await userManager.GetUsersInRoleAsync(IdentityRoleNames.AdminHr)).Count;
        logger.LogInformation(
            "{EventName} completed with {UserCount} users and {AdminHrCount} Admin HR users",
            "Identity.Roles.Seeded", users.Count, adminCount);
    }
}
