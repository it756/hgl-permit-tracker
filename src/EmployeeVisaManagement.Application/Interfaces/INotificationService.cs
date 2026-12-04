using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface INotificationService
{
    Task NotifySyncFailureAsync(Guid syncRunId, string message, CancellationToken cancellationToken);
    Task<VisaExpiryReminderScanResult> ProcessVisaExpiryRemindersAsync(DateOnly today, CancellationToken cancellationToken);
    Task SendAccountApprovalEmailAsync(string userId, string recipientEmail, string recipientName, CancellationToken cancellationToken);
    Task NotifyAdminHrOfPendingSheetProposalsAsync(int proposalCount, CancellationToken cancellationToken);
    Task SendPasswordResetEmailAsync(
        string userId,
        string recipientEmail,
        string recipientName,
        string resetToken,
        CancellationToken cancellationToken);
    Task<List<Notification>> GetForUserAsync(string userId, bool? isRead, int count, CancellationToken cancellationToken);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken);
    Task<bool> SetReadStateAsync(Guid notificationId, string userId, bool isRead, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken);
}

public sealed record VisaExpiryReminderScanResult(
    DateOnly ProcessingDateUtc,
    int EmployeesMatched,
    int NotificationsCreated,
    int EmailAttempts,
    int EmailsSent,
    int EmailFailures);

public interface INotificationEmailSender
{
    Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken);
}
