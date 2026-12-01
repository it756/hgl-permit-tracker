using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net;
using System.Text;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class NotificationService(
    ApplicationDbContext context,
    INotificationEmailSender emailSender,
    ILogger<NotificationService> logger) : INotificationService
{
    private static readonly int[] ReminderDays = [60, 30, 14];

    public async Task NotifySyncFailureAsync(Guid syncRunId, string message, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        var createdCount = 0;
        var users = await context.Users.Where(user => user.EnableNotifications).ToListAsync(cancellationToken);
        foreach (var user in users)
        {
            var key = $"sync-failed:{syncRunId}:{user.Id}";
            if (!await context.Set<Notification>().AnyAsync(item => item.DeduplicationKey == key, cancellationToken))
            {
                context.Add(NewNotification(user.Id, "SyncFailure", "Google Sheets sync failed", message, key));
                createdCount++;
            }
        }
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "{EventName} completed for {SyncRunId} with {CreatedCount} notifications in {DurationMs:0.000} ms",
            "Notification.SyncFailure.Created", syncRunId, createdCount,
            Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
    }

    public async Task<VisaExpiryReminderScanResult> ProcessVisaExpiryRemindersAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        var createdCount = 0;
        var emailAttemptCount = 0;
        var emailFailureCount = 0;
        var emailSentCount = 0;
        var users = await context.Users.Where(user => user.EnableNotifications)
            .ToListAsync(cancellationToken);
        var employees = await context.Employees.Where(employee => employee.PermitExpiryDate != null)
            .ToListAsync(cancellationToken);
        var reminders = employees
            .Where(employee => employee.PermitExpiryDate.HasValue)
            .Select(employee => new
            {
                Employee = employee,
                DaysRemaining = employee.PermitExpiryDate!.Value.DayNumber - today.DayNumber
            })
            .Where(item => ReminderDays.Contains(item.DaysRemaining))
            .GroupBy(item => item.DaysRemaining);
        var matchedEmployeeCount = reminders.Sum(group => group.Count());

        foreach (var reminderGroup in reminders)
        {
            foreach (var user in users)
            {
                var groupNotifications = new List<(Employee Employee, Notification Notification)>();
                foreach (var item in reminderGroup)
                {
                    var employee = item.Employee;
                    var key = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:{reminderGroup.Key}:{user.Id}";
                    var notification = await context.Set<Notification>().FirstOrDefaultAsync(
                        value => value.DeduplicationKey == key, cancellationToken);
                    if (notification is null)
                    {
                        notification = NewNotification(user.Id, "VisaExpiry",
                            $"Permit expires in {reminderGroup.Key} days",
                            $"{employee.FullName} ({employee.EmployeeId}) has a permit expiring on {employee.PermitExpiryDate:yyyy-MM-dd}.", key);
                        context.Add(notification);
                        createdCount++;
                    }

                    groupNotifications.Add((employee, notification));
                }

                await context.SaveChangesAsync(cancellationToken);

                var pendingEmails = groupNotifications
                    .Where(item => item.Notification.EmailSentAt is null)
                    .ToList();
                if (pendingEmails.Count == 0 || string.IsNullOrWhiteSpace(user.Email)) continue;

                emailAttemptCount++;
                try
                {
                    var reminderDays = reminderGroup.Key;
                    var subject = $"Permit expiry reminder - next {reminderDays} days";
                    var body = BuildVisaExpiryEmail(reminderDays, pendingEmails.Select(item => item.Employee));
                    await emailSender.SendAsync(user.Email, subject, body, cancellationToken);
                    var sentAt = DateTimeOffset.UtcNow;
                    foreach (var item in pendingEmails)
                        item.Notification.EmailSentAt = sentAt;
                    await context.SaveChangesAsync(cancellationToken);
                    emailSentCount++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception exception)
                {
                    // emailFailureCount++;
                    // logger.LogError(
                    //     "{EventName} failed for {RecipientUserId} at {ReminderDaysRemaining} days for {EmployeeCount} employees with {ExceptionType}",
                    //     "Integration.Email.Send.Failed", user.Id, reminderGroup.Key, pendingEmails.Count,
                    //     exception.GetType().FullName);
                    emailFailureCount++;

                    logger.LogError(
                        exception,
                        "{EventName} failed for {RecipientUserId} at {ReminderDaysRemaining} days for {EmployeeCount} employees",
                        "Integration.Email.Send.Failed",
                        user.Id,
                        reminderGroup.Key,
                        pendingEmails.Count);
                }
            }
        }
        logger.LogInformation(
            "{EventName} completed for {ProcessingDateUtc} in {DurationMs:0.000} ms with {CreatedCount} notifications, {EmailAttemptCount} email attempts, {EmailSentCount} sent, and {EmailFailureCount} failed",
            "Notification.VisaExpiry.Processed", today, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
            createdCount, emailAttemptCount, emailSentCount, emailFailureCount);
        return new VisaExpiryReminderScanResult(today, matchedEmployeeCount, createdCount,
            emailAttemptCount, emailSentCount, emailFailureCount);
    }

    public async Task<List<Notification>> GetForUserAsync(string userId, bool? isRead, int count, CancellationToken cancellationToken)
    {
        var query = context.Set<Notification>().AsNoTracking().Where(item => item.UserId == userId);
        if (isRead.HasValue) query = query.Where(item => (item.ReadAt != null) == isRead.Value);
        var items = await query.OrderByDescending(item => item.CreatedAt)
            .Take(Math.Clamp(count, 1, 100)).ToListAsync(cancellationToken);
        logger.LogInformation(
            "{EventName} completed for {UserId} with {NotificationCount} results",
            "Notification.List.Retrieved", userId, items.Count);
        return items;
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken)
    {
        var count = await context.Set<Notification>()
            .CountAsync(item => item.UserId == userId && item.ReadAt == null, cancellationToken);
        logger.LogInformation(
            "{EventName} completed for {UserId} with {UnreadCount} notifications",
            "Notification.UnreadCount.Retrieved", userId, count);
        return count;
    }

    public async Task<bool> SetReadStateAsync(Guid notificationId, string userId, bool isRead, CancellationToken cancellationToken)
    {
        var notification = await context.Set<Notification>().FirstOrDefaultAsync(
            item => item.Id == notificationId && item.UserId == userId, cancellationToken);
        if (notification is null) return false;
        notification.ReadAt = isRead ? DateTimeOffset.UtcNow : null;
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "{EventName} completed for {NotificationId} with {ReadState}",
            "Notification.ReadState.Updated", notificationId, isRead ? "Read" : "Unread");
        return true;
    }

    public async Task<int> MarkAllReadAsync(string userId, CancellationToken cancellationToken)
    {
        var unread = await context.Set<Notification>().Where(item => item.UserId == userId && item.ReadAt == null)
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        unread.ForEach(item => item.ReadAt = now);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "{EventName} completed for {UserId} with {UpdatedCount} notifications marked read",
            "Notification.AllRead.Updated", userId, unread.Count);
        return unread.Count;
    }

    private static Notification NewNotification(string userId, string type, string title, string message, string key) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, Type = type, Title = title, Message = message,
        DeduplicationKey = key, CreatedAt = DateTimeOffset.UtcNow
    };

    private static string BuildVisaExpiryEmail(int reminderPeriod, IEnumerable<Employee> employees)
    {
        var employeeList = employees.ToList();
        var rows = new StringBuilder();
        foreach (var employee in employeeList)
        {
            rows.Append("<tr>")
                .Append("<td>").Append(WebUtility.HtmlEncode(employee.EmployeeId)).Append("</td>")
                .Append("<td>").Append(WebUtility.HtmlEncode(employee.FullName)).Append("</td>")
                .Append("<td>").Append(WebUtility.HtmlEncode(employee.PermitType.ToString())).Append("</td>")
                .Append("<td>").Append(employee.PermitExpiryDate?.ToString("yyyy-MM-dd") ?? "").Append("</td>")
                .Append("<td>").Append(WebUtility.HtmlEncode(employee.Subsidiary.ToString())).Append("</td>")
                .Append("<td>").Append(WebUtility.HtmlEncode(employee.RenewalDecision?.ToString() ?? "")).Append("</td>")
                .Append("</tr>");
        }

        return $"""
            <!doctype html>
            <html><body style="font-family:Arial,sans-serif;color:#222;line-height:1.5">
            <p>Dear HR Team,</p>
            <p>This is an automated reminder from the Employee Visa Management System.</p>
            <p>The following employee(s) have permits approaching their expiry dates within the next {reminderPeriod} days.</p>
            <p>Please review the employee details below and take the necessary action regarding their permit renewals.</p>
            <h3>Employees with Upcoming Permit Expiries</h3>
            <table style="border-collapse:collapse;width:100%" border="1" cellpadding="8" cellspacing="0">
              <thead><tr><th>Employee ID</th><th>Employee Name</th><th>Permit Type</th><th>Expiry Date</th><th>Subsidiary</th><th>Renewal Decision</th></tr></thead>
              <tbody>{rows}</tbody>
            </table>
            <p><strong>Total Employees:</strong> {employeeList.Count}</p>
            <p>This is an automatically generated notification. No reply is required.</p>
            <p>Kind regards,<br>Employee Visa Management System</p>
            </body></html>
            """;
    }
}
