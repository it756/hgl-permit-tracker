using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Identity;
using EmployeeVisaManagement.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Identity.Services;

public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext context,
    ILogger<IdentityService> logger) : IIdentityService
{
    private static bool IsDeactivated(ApplicationUser user) =>
        user.LockoutEnd == DateTimeOffset.MaxValue;

    public async Task<bool> EmailExistsAsync(string email)
    {
        return await userManager.FindByEmailAsync(email) is not null;
    }

    public async Task<(UserDto? User, List<string> Errors)> CreateUserAsync(
        string fullName,
        string email,
        string password,
        string initials)
    {

        var user = new ApplicationUser
        {
            FullName = fullName,
            UserName = email,
            Email = email,
            Initials = initials,
            EnableNotifications = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            var errors = result.Errors
                .Select(error => error.Description)
                .ToList();

            return (null, errors);
        }

        var roleResult = await userManager.AddToRoleAsync(user, IdentityRoleNames.PendingApproval);
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            return (null, roleResult.Errors.Select(error => error.Description).ToList());
        }
        return (await ToUserDtoAsync(user), new List<string>());
    }

    public async Task<bool> CheckPasswordAsync(
        string userId,
        string password)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user is null)
            return false;

        return await userManager.CheckPasswordAsync(user, password);
    }

    public async Task<UserAuthenticationResult> AuthenticateAsync(string email, string password)
    {
        var totalTimer = Stopwatch.StartNew();

        var lookupTimer = Stopwatch.StartNew();

        var user = await userManager.FindByEmailAsync(email);

        lookupTimer.Stop();

        logger.LogInformation(
            "Identity.Login.UserLookupCompleted: DurationMs={DurationMs}, UserFound={UserFound}",
            lookupTimer.Elapsed.TotalMilliseconds,
            user is not null);

        if (user is null)
            return UserAuthenticationResult.Rejected(LoginFailureReason.InvalidCredentials);

        if (IsDeactivated(user))
        {
            var passwordIsValid = await userManager.CheckPasswordAsync(user, password);
            return UserAuthenticationResult.Rejected(passwordIsValid
                ? LoginFailureReason.AccountDeactivated
                : LoginFailureReason.InvalidCredentials);
        }

        var passwordTimer = Stopwatch.StartNew();

        var result = await signInManager.CheckPasswordSignInAsync(
            user,
            password,
            lockoutOnFailure: true);

        passwordTimer.Stop();

        logger.LogInformation(
            "Identity.Login.PasswordVerificationCompleted: DurationMs={DurationMs}, Succeeded={Succeeded}",
            passwordTimer.Elapsed.TotalMilliseconds,
            result.Succeeded);

        if (!result.Succeeded)
            return UserAuthenticationResult.Rejected(LoginFailureReason.InvalidCredentials);

        if (await userManager.IsInRoleAsync(user, IdentityRoleNames.PendingApproval))
            return UserAuthenticationResult.Rejected(LoginFailureReason.AccountPendingApproval);

        var dtoTimer = Stopwatch.StartNew();

        var userDto = await ToUserDtoAsync(user);

        dtoTimer.Stop();
        totalTimer.Stop();

        logger.LogInformation(
            "Identity.Login.AuthenticationCompleted: LookupMs={LookupMs}, PasswordMs={PasswordMs}, DtoMs={DtoMs}, TotalMs={TotalMs}",
            lookupTimer.Elapsed.TotalMilliseconds,
            passwordTimer.Elapsed.TotalMilliseconds,
            dtoTimer.Elapsed.TotalMilliseconds,
            totalTimer.Elapsed.TotalMilliseconds);

        return UserAuthenticationResult.Authenticated(userDto);
    }


    public async Task<UserDto?> GetUserByIdAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user is null)
            return null;

        return await ToUserDtoAsync(user);
    }

    public async Task<List<UserDto>> GetAllUsersAsync()
    {
        var users = await userManager.Users
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Email)
            .ToListAsync();
        var result = new List<UserDto>(users.Count);
        foreach (var user in users)
            result.Add(await ToUserDtoAsync(user));
        return result;
    }

    public async Task<(UserDto? User, List<string> Errors)> SetUserRoleAsync(
        string actorUserId,
        string targetUserId,
        string role)
    {
        if (role is not (IdentityRoleNames.AdminHr or IdentityRoleNames.Hr))
            return (null, ["Role must be 'Admin HR' or 'HR'."]);

        var actor = await userManager.FindByIdAsync(actorUserId);
        if (actor is null || !await userManager.IsInRoleAsync(actor, IdentityRoleNames.AdminHr))
            return (null, ["Only Admin HR users can change user roles."]);

        var user = await userManager.FindByIdAsync(targetUserId);
        if (user is null)
            return (null, ["User not found."]);

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count == 1 && currentRoles[0] == role)
            return (await ToUserDtoAsync(user), []);

        if (currentRoles.Contains(IdentityRoleNames.AdminHr) && role == IdentityRoleNames.Hr)
        {
            if (user.IsPrimaryAdminHr)
                return (null, ["The primary Admin HR cannot be demoted."]);
            if (!actor.IsPrimaryAdminHr)
                return (null, ["Only the primary Admin HR can demote another Admin HR."]);

            var admins = await userManager.GetUsersInRoleAsync(IdentityRoleNames.AdminHr);
            if (admins.Count <= 1)
                return (null, ["The last Admin HR user cannot be demoted."]);
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        if (currentRoles.Count > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!removeResult.Succeeded)
                return (null, removeResult.Errors.Select(error => error.Description).ToList());
        }

        var addResult = await userManager.AddToRoleAsync(user, role);
        if (!addResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (null, addResult.Errors.Select(error => error.Description).ToList());
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (null, stampResult.Errors.Select(error => error.Description).ToList());
        }

        await transaction.CommitAsync();
        return (await ToUserDtoAsync(user), []);
    }

    public async Task<(UserDto? User, List<string> Errors)> DeactivateUserAsync(
        string actorUserId,
        string targetUserId)
    {
        var actor = await userManager.FindByIdAsync(actorUserId);
        if (actor is null || !await userManager.IsInRoleAsync(actor, IdentityRoleNames.AdminHr))
            return (null, ["Only Admin HR users can deactivate accounts."]);

        var user = await userManager.FindByIdAsync(targetUserId);
        if (user is null)
            return (null, ["User not found."]);
        if (actorUserId == targetUserId)
            return (null, ["You cannot deactivate your own account."]);
        if (user.IsPrimaryAdminHr)
            return (null, ["The primary Admin HR cannot be deactivated."]);

        await using var transaction = await context.Database.BeginTransactionAsync();
        var enableLockoutResult = await userManager.SetLockoutEnabledAsync(user, true);
        if (!enableLockoutResult.Succeeded)
            return (null, enableLockoutResult.Errors.Select(error => error.Description).ToList());

        var lockoutResult = await userManager.SetLockoutEndDateAsync(
            user,
            DateTimeOffset.MaxValue);
        if (!lockoutResult.Succeeded)
            return (null, lockoutResult.Errors.Select(error => error.Description).ToList());

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
            return (null, stampResult.Errors.Select(error => error.Description).ToList());

        var revokedAt = DateTimeOffset.UtcNow;
        await context.RefreshToken
            .Where(refreshToken => refreshToken.UserId == user.Id && refreshToken.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(refreshToken => refreshToken.RevokedAt, revokedAt)
                .SetProperty(refreshToken => refreshToken.UpdatedAt, revokedAt));

        await transaction.CommitAsync();
        return (await ToUserDtoAsync(user), []);
    }

    public async Task<(UserDto? User, List<string> Errors)> ReactivateUserAsync(
        string actorUserId,
        string targetUserId)
    {
        var actor = await userManager.FindByIdAsync(actorUserId);
        if (actor is null || !await userManager.IsInRoleAsync(actor, IdentityRoleNames.AdminHr))
            return (null, ["Only Admin HR users can reactivate accounts."]);

        var user = await userManager.FindByIdAsync(targetUserId);
        if (user is null)
            return (null, ["User not found."]);
        if (!IsDeactivated(user))
            return (null, ["User account is not deactivated."]);

        await using var transaction = await context.Database.BeginTransactionAsync();
        var lockoutResult = await userManager.SetLockoutEndDateAsync(user, null);
        if (!lockoutResult.Succeeded)
            return (null, lockoutResult.Errors.Select(error => error.Description).ToList());

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
            return (null, stampResult.Errors.Select(error => error.Description).ToList());

        await transaction.CommitAsync();
        return (await ToUserDtoAsync(user), []);
    }

    private async Task<UserDto> ToUserDtoAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        var isApproved = !roles.Contains(IdentityRoleNames.PendingApproval);
        var isActive = !IsDeactivated(user);
        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email!,
            Initials = user.Initials,
            Roles = roles.Where(role => role != IdentityRoleNames.PendingApproval).ToList(),
            SecurityStamp = await userManager.GetSecurityStampAsync(user) ?? string.Empty,
            IsPrimaryAdminHr = user.IsPrimaryAdminHr,
            IsApproved = isApproved,
            IsActive = isActive,
            EnableNotifications = user.EnableNotifications,
            CreatedAt = user.CreatedAt,
            LastUpdatedAt = user.LastUpdatedAt
        };
    }

}
