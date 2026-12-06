using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.UserManagement.Commands.SetUserRole;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace EmployeeVisaManagement.Tests;

public sealed class SetUserRoleCommandHandlerTests
{
    [Fact]
    public async Task Assigning_a_role_to_pending_user_sends_account_approval_email()
    {
        var pendingUser = CreateUser(isApproved: false);
        var approvedUser = CreateUser(isApproved: true);
        var identity = new TestIdentityService(pendingUser, approvedUser);
        var notifications = new TestNotificationService();
        var handler = new SetUserRoleCommandHandler(
            identity,
            notifications,
            NullLogger<SetUserRoleCommandHandler>.Instance);

        var result = await handler.Handle(
            new SetUserRoleCommand(pendingUser.Id, "HR", "admin-id"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal((approvedUser.Id, approvedUser.Email, approvedUser.FullName), notifications.ApprovalEmail);
    }

    [Fact]
    public async Task Changing_role_of_approved_user_does_not_send_another_approval_email()
    {
        var approvedUser = CreateUser(isApproved: true);
        var identity = new TestIdentityService(approvedUser, approvedUser);
        var notifications = new TestNotificationService();
        var handler = new SetUserRoleCommandHandler(
            identity,
            notifications,
            NullLogger<SetUserRoleCommandHandler>.Instance);

        var result = await handler.Handle(
            new SetUserRoleCommand(approvedUser.Id, "Admin HR", "admin-id"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(notifications.ApprovalEmail);
    }

    private static UserDto CreateUser(bool isApproved) => new()
    {
        Id = "user-id",
        FullName = "Sample User",
        Email = "sample@example.test",
        IsApproved = isApproved
    };

    private sealed class TestIdentityService(UserDto existingUser, UserDto updatedUser) : IIdentityService
    {
        public Task<UserDto?> GetUserByIdAsync(string userId) => Task.FromResult<UserDto?>(existingUser);

        public Task<(UserDto? User, List<string> Errors)> SetUserRoleAsync(
            string actorUserId,
            string targetUserId,
            string role) =>
            Task.FromResult<(UserDto?, List<string>)>((updatedUser, []));

        public Task<bool> EmailExistsAsync(string email) => throw new NotSupportedException();
        public Task<bool> CheckPasswordAsync(string userId, string password) => throw new NotSupportedException();
        public Task<(UserDto? User, List<string> Errors)> CreateUserAsync(
            string fullName,
            string email,
            string password,
            string initials) => throw new NotSupportedException();
        public Task<UserAuthenticationResult> AuthenticateAsync(string email, string password) => throw new NotSupportedException();
        public Task<List<UserDto>> GetAllUsersAsync() => throw new NotSupportedException();
        public Task<(UserDto? User, List<string> Errors)> DeactivateUserAsync(
            string actorUserId,
            string targetUserId) => throw new NotSupportedException();
        public Task<(UserDto? User, List<string> Errors)> ReactivateUserAsync(
            string actorUserId,
            string targetUserId) => throw new NotSupportedException();
    }

    private sealed class TestNotificationService : INotificationService
    {
        public (string UserId, string Email, string Name)? ApprovalEmail { get; private set; }

        public Task SendAccountApprovalEmailAsync(
            string userId,
            string recipientEmail,
            string recipientName,
            CancellationToken cancellationToken)
        {
            ApprovalEmail = (userId, recipientEmail, recipientName);
            return Task.CompletedTask;
        }

        public Task SendPasswordResetEmailAsync(
            string userId,
            string recipientEmail,
            string recipientName,
            string resetToken,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task NotifySyncFailureAsync(Guid syncRunId, string message, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<VisaExpiryReminderScanResult> ProcessVisaExpiryRemindersAsync(
            DateOnly today,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task NotifyAdminHrOfPendingSheetProposalsAsync(
            int proposalCount,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<List<Notification>> GetForUserAsync(
            string userId,
            bool? isRead,
            int count,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<bool> SetReadStateAsync(
            Guid notificationId,
            string userId,
            bool isRead,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
