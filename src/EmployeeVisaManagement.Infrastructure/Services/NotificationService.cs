using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net;
using System.Text;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class NotificationService(
    ApplicationDbContext context,
    INotificationEmailSender emailSender,
    IOptions<NotificationEmailOptions> emailOptions,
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
        var expiredEmployees = employees
            .Where(employee => employee.PermitExpiryDate < today)
            .ToList();
        var matchedEmployeeCount = reminders.Sum(group => group.Count()) + expiredEmployees.Count;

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
                var reminderDays = reminderGroup.Key;
                var subject = $"Permit expiry reminder - next {reminderDays} days";
                var emailSent = await TrySendEmailAsync(
                    user.Id,
                    user.Email,
                    subject,
                    () => BuildVisaExpiryEmail(reminderDays, pendingEmails.Select(item => item.Employee)),
                    "visa-expiry-reminder",
                    cancellationToken);
                if (emailSent)
                {
                    var sentAt = DateTimeOffset.UtcNow;
                    foreach (var item in pendingEmails)
                        item.Notification.EmailSentAt = sentAt;
                    await context.SaveChangesAsync(cancellationToken);
                    emailSentCount++;
                }
                else emailFailureCount++;
            }
        }

        foreach (var user in users)
        {
            var groupNotifications = new List<(Employee Employee, Notification Notification)>();
            foreach (var employee in expiredEmployees)
            {
                var key = $"visa-expired:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:{user.Id}";
                var notification = await context.Set<Notification>().FirstOrDefaultAsync(
                    value => value.DeduplicationKey == key, cancellationToken);
                if (notification is null)
                {
                    notification = NewNotification(user.Id, "VisaExpired",
                        "Permit has expired",
                        $"{employee.FullName} ({employee.EmployeeId}) has a permit that expired on {employee.PermitExpiryDate:yyyy-MM-dd}.",
                        key);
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
            var emailSent = await TrySendEmailAsync(
                user.Id,
                user.Email,
                "Expired permit notification",
                () => BuildExpiredVisaEmail(pendingEmails.Select(item => item.Employee)),
                "expired-visa-notification",
                cancellationToken);
            if (emailSent)
            {
                var sentAt = DateTimeOffset.UtcNow;
                foreach (var item in pendingEmails)
                    item.Notification.EmailSentAt = sentAt;
                await context.SaveChangesAsync(cancellationToken);
                emailSentCount++;
            }
            else emailFailureCount++;
        }

        logger.LogInformation(
            "{EventName} completed for {ProcessingDateUtc} in {DurationMs:0.000} ms with {CreatedCount} notifications, {EmailAttemptCount} email attempts, {EmailSentCount} sent, and {EmailFailureCount} failed",
            "Notification.VisaExpiry.Processed", today, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
            createdCount, emailAttemptCount, emailSentCount, emailFailureCount);
        return new VisaExpiryReminderScanResult(today, matchedEmployeeCount, createdCount,
            emailAttemptCount, emailSentCount, emailFailureCount);
    }

    public async Task SendAccountApprovalEmailAsync(
        string userId,
        string recipientEmail,
        string recipientName,
        CancellationToken cancellationToken)
    {
        await TrySendEmailAsync(
            userId,
            recipientEmail,
            "Your account has been approved",
            () => BuildAccountApprovalEmail(recipientName),
            "account-approval",
            cancellationToken);
    }

    public async Task SendPasswordResetEmailAsync(
        string userId,
        string recipientEmail,
        string recipientName,
        string resetToken,
        CancellationToken cancellationToken)
    {
        var route = $"reset-password?email={Uri.EscapeDataString(recipientEmail)}&token={Uri.EscapeDataString(resetToken)}";
        await TrySendEmailAsync(
            userId,
            recipientEmail,
            "Reset your Employee Visa Management password",
            () => BuildPasswordResetEmail(recipientName, route),
            "password-reset",
            cancellationToken);
    }

    public async Task NotifyAdminHrOfPendingSheetProposalsAsync(
        int proposalCount,
        CancellationToken cancellationToken)
    {
        if (proposalCount <= 0) return;

        try
        {
            var recipients = await (
                from user in context.Users.AsNoTracking()
                join userRole in context.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                join role in context.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where role.Name == IdentityRoleNames.AdminHr &&
                    user.EnableNotifications &&
                    user.Email != null &&
                    user.Email != string.Empty
                select new { user.Id, user.Email })
                .Distinct()
                .ToListAsync(cancellationToken);

            var subject = proposalCount == 1
                ? "A new Google Sheets proposal is pending review"
                : $"{proposalCount} new Google Sheets proposals are pending review";
            foreach (var recipient in recipients)
            {
                await TrySendEmailAsync(
                    recipient.Id,
                    recipient.Email!,
                    subject,
                    () => BuildPendingProposalsEmail(proposalCount),
                    "pending-sheet-proposals",
                    cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "{EventName} failed while finding Admin HR recipients for {ProposalCount} proposals",
                "Notification.PendingSheetProposals.Failed",
                proposalCount);
        }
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

    private async Task<bool> TrySendEmailAsync(
        string userId,
        string recipientEmail,
        string subject,
        Func<string> bodyFactory,
        string notificationType,
        CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(recipientEmail, subject, bodyFactory(), cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "{EventName} failed for {RecipientUserId} and {NotificationType}",
                "Integration.Email.Send.Failed",
                userId,
                notificationType);
            return false;
        }
    }

    private string BuildVisaExpiryEmail(int reminderPeriod, IEnumerable<Employee> employees) =>
        BuildPermitEmail(
            "Employees with Upcoming Permit Expiries",
            $"The following employee(s) have permits approaching their expiry dates within the next {reminderPeriod} days.",
            employees,
            "employees");

    private string BuildExpiredVisaEmail(IEnumerable<Employee> employees) =>
        BuildPermitEmail(
            "Employees with Expired Permits",
            "The following employee(s) have permits that have expired.",
            employees,
            "employees");

    private string BuildPermitEmail(
        string heading,
        string description,
        IEnumerable<Employee> employees,
        string route)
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

        var websiteUrl = WebUtility.HtmlEncode(GetWebsiteUrl(route));
        return $"""
            <!doctype html>
            <html><body style="font-family:Arial,sans-serif;color:#222;line-height:1.5">
            <p>Dear HR Team,</p>
            <p>This is an automated reminder from the Employee Visa Management System.</p>
            <p>{WebUtility.HtmlEncode(description)}</p>
            <p>Please review the employee details below and take the necessary action regarding their permit renewals.</p>
            <h3>{WebUtility.HtmlEncode(heading)}</h3>
            <table style="border-collapse:collapse;width:100%" border="1" cellpadding="8" cellspacing="0">
              <thead><tr><th>Employee ID</th><th>Employee Name</th><th>Permit Type</th><th>Expiry Date</th><th>Subsidiary</th><th>Renewal Decision</th></tr></thead>
              <tbody>{rows}</tbody>
            </table>
            <p><strong>Total Employees:</strong> {employeeList.Count}</p>
            <p><a href="{websiteUrl}">Open the employee register</a></p>
            <p>This is an automatically generated notification. No reply is required.</p>
            <p>Kind regards,<br>Employee Visa Management System</p>
            </body></html>
            """;
    }

    private string BuildAccountApprovalEmail(string recipientName)
    {
        var websiteUrl = WebUtility.HtmlEncode(GetWebsiteUrl());
        return $"""
            <!doctype html>
            <html><body style="font-family:Arial,sans-serif;color:#222;line-height:1.5">
            <p>Hello {WebUtility.HtmlEncode(recipientName)},</p>
            <p>Your Employee Visa Management account has been approved. You can now sign in and access the application.</p>
            <p><a href="{websiteUrl}">Open Employee Visa Management</a></p>
            <p>This is an automatically generated notification. No reply is required.</p>
            <p>Kind regards,<br>Employee Visa Management System</p>
            </body></html>
            """;
    }

    private string BuildPasswordResetEmail(string recipientName, string route)
    {
        var websiteUrl = WebUtility.HtmlEncode(GetWebsiteUrl(route));
        return $"""
            <!doctype html>
            <html><body style="font-family:Arial,sans-serif;color:#222;line-height:1.5">
            <p>Hello {WebUtility.HtmlEncode(recipientName)},</p>
            <p>We received a request to reset the password associated with your Employee Visa Management account.</p>
            <p>To choose a new password, click the link below:</p>
            <p><a href="{websiteUrl}" style="display:inline-block;padding:12px 20px;background-color:#1b4c50;color:#ffffff;text-decoration:none;border-radius:4px;font-weight:bold">Reset My Password</a></p>
            <p>This password-reset link:</p>
            <ul>
              <li>Expires after <strong>15 minutes</strong>.</li>
              <li>Can only be used once.</li>
              <li>Should not be shared with anyone.</li>
            </ul>
            <p>If you did not request a password reset, you can safely ignore this email. Your existing password will remain unchanged.</p>
            <p>Regards,<br>Employee Visa Management System</p>
            <p><em>This is an automated notification. Please do not reply to this message.</em></p>
            </body></html>
            """;
    }

    private string BuildPendingProposalsEmail(int proposalCount)
    {
        var websiteUrl = WebUtility.HtmlEncode(GetWebsiteUrl("sheet"));
        var proposalDescription = proposalCount == 1
            ? "1 new Google Sheets proposal is waiting for review."
            : $"{proposalCount} new Google Sheets proposals are waiting for review.";
        return $"""
            <!doctype html>
            <html><body style="font-family:Arial,sans-serif;color:#222;line-height:1.5">
            <p>Dear Admin HR Team,</p>
            <p>{proposalDescription}</p>
            <p><a href="{websiteUrl}">Review Google Sheets proposals</a></p>
            <p>This is an automatically generated notification. No reply is required.</p>
            <p>Kind regards,<br>Employee Visa Management System</p>
            </body></html>
            """;
    }

    private string GetWebsiteUrl(string? route = null)
    {
        var configuredUrl = emailOptions.Value.WebsiteUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("EmailSettings:WebsiteUrl must be an absolute HTTP or HTTPS URL.");

        return route is null ? configuredUrl : $"{configuredUrl}/{route.TrimStart('/')}";
    }
}
