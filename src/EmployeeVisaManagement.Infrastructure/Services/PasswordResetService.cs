using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Identity;
using EmployeeVisaManagement.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class PasswordResetService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext context,
    INotificationService notificationService,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    private const string InvalidResetLinkMessage = "The password reset link is invalid or has expired.";

    public async Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null ||
            string.IsNullOrWhiteSpace(user.Email) ||
            await userManager.IsInRoleAsync(user, IdentityRoleNames.PendingApproval))
        {
            return;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        try
        {
            await notificationService.SendPasswordResetEmailAsync(
                user.Id,
                user.Email,
                user.FullName,
                token,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "{EventName} failed for user {UserId}",
                "Identity.PasswordReset.EmailFailed",
                user.Id);
        }
    }

    public async Task<Result<bool>> ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null ||
            await userManager.IsInRoleAsync(user, IdentityRoleNames.PendingApproval))
        {
            return Result<bool>.Fail(InvalidResetLinkMessage);
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var resetResult = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!resetResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            var passwordErrors = resetResult.Errors
                .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
                .Select(error => error.Description)
                .ToList();

            return passwordErrors.Count > 0
                ? Result<bool>.Fail(passwordErrors)
                : Result<bool>.Fail(InvalidResetLinkMessage);
        }

        var revokedAt = DateTimeOffset.UtcNow;
        await context.RefreshToken
            .Where(refreshToken => refreshToken.UserId == user.Id && refreshToken.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(refreshToken => refreshToken.RevokedAt, revokedAt)
                    .SetProperty(refreshToken => refreshToken.UpdatedAt, revokedAt),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
