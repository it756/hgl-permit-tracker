using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface INotificationService
{
    Task NotifySyncFailureAsync(Guid syncRunId, string message, CancellationToken cancellationToken);
    Task ProcessVisaExpiryRemindersAsync(DateOnly today, CancellationToken cancellationToken);
    Task<List<Notification>> GetForUserAsync(string userId, bool? isRead, int count, CancellationToken cancellationToken);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken);
    Task<bool> SetReadStateAsync(Guid notificationId, string userId, bool isRead, CancellationToken cancellationToken);
    Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken);
}

public interface INotificationEmailSender
{
    Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken);
}
