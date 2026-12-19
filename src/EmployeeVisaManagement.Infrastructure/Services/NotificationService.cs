using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net;
using System.Text;
using Npgsql;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class NotificationService(
    ApplicationDbContext context,
    INotificationEmailSender emailSender,
    IOptions<NotificationEmailOptions> emailOptions,
    ILogger<NotificationService> logger,
    Func<CancellationToken, Task>? afterVisaExpiryClaim = null) : INotificationService
{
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
        var matchedEmployeeCount = 0;

        foreach (var employee in employees)
        {
            var eventName = PermitExpiryRangeResolver.ResolveNotificationEvent(employee.PermitExpiryDate, today);
            if (eventName is null)
                continue;

            matchedEmployeeCount++;
            foreach (var user in users)
            {
                if (string.IsNullOrWhiteSpace(user.Email))
                    continue;

                var key = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:{eventName}:{user.Id}";
                if (await EnsureVisaExpiryNotificationAsync(
                    employee,
                    user,
                    eventName,
                    key,
                    cancellationToken))
                    createdCount++;
            }
        }

        foreach (var eventName in new[] { "31-60", "15-30", "1-14", "expired-today" })
        {
            foreach (var user in users)
            {
                if (string.IsNullOrWhiteSpace(user.Email))
                    continue;

                var claimId = await ClaimPendingVisaExpiryNotificationsAsync(
                    user.Id,
                    eventName,
                    today,
                    cancellationToken);
                if (!claimId.HasValue)
                    continue;

                // Deterministic boundary for integration tests; production leaves this unset.
                if (afterVisaExpiryClaim is not null)
                    await afterVisaExpiryClaim(cancellationToken);

                var claimed = await context.Set<Notification>()
                    .AsNoTracking()
                    .Where(notification =>
                        notification.UserId == user.Id &&
                        notification.ClaimId == claimId &&
                        notification.DeliveryStatus == "Processing")
                    .ToListAsync(cancellationToken);
                if (claimed.Count == 0)
                    continue;

                var employeeIds = claimed
                    .Select(notification => TryParseVisaExpiryKey(notification.DeduplicationKey)?.EmployeeId)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToHashSet();
                var employeesForEmail = await context.Employees
                    .AsNoTracking()
                    .Where(employee => employeeIds.Contains(employee.Id))
                    .ToListAsync(cancellationToken);
                // Keep this unfiltered set for distinguishing stale employees from orphans.
                var resolvedEmployeeRecords = employeesForEmail;
                var claimedNotifications = await context.Set<Notification>()
                    .Where(notification => notification.ClaimId == claimId)
                    .ToListAsync(cancellationToken);
                var resolvedNotifications = claimedNotifications
                    .Where(notification =>
                    {
                        var key = TryParseVisaExpiryKey(notification.DeduplicationKey);
                        if (!key.HasValue ||
                            !resolvedEmployeeRecords.Any(employee => employee.Id == key.Value.EmployeeId))
                            return false;
                        var employee = resolvedEmployeeRecords.Single(item => item.Id == key.Value.EmployeeId);
                        return employee.PermitExpiryDate == key.Value.ExpiryDate &&
                            PermitExpiryRangeResolver.ResolveNotificationEvent(employee.PermitExpiryDate, today) == key.Value.EventName &&
                            key.Value.EventName == eventName &&
                            notification.DeliveryStatus == "Processing";
                    })
                    .ToList();
                var resolvedEmployeeIds = resolvedNotifications
                    .Select(notification => TryParseVisaExpiryKey(notification.DeduplicationKey)?.EmployeeId)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .ToHashSet();
                employeesForEmail = employeesForEmail
                    .Where(employee => resolvedEmployeeIds.Contains(employee.Id))
                    .ToList();
                var unresolvedNotifications = claimedNotifications
                    .Except(resolvedNotifications)
                    .ToList();
                var orphanedNotifications = unresolvedNotifications
                    .Where(notification =>
                    {
                        var key = TryParseVisaExpiryKey(notification.DeduplicationKey);
                        return !key.HasValue ||
                            !resolvedEmployeeRecords.Any(employee => employee.Id == key.Value.EmployeeId);
                    })
                    .ToList();
                var supersededNotifications = unresolvedNotifications
                    .Except(orphanedNotifications)
                    .ToList();

                if (orphanedNotifications.Count > 0)
                {
                    foreach (var notification in orphanedNotifications)
                    {
                        notification.DeliveryStatus = "Pending";
                        notification.ClaimId = null;
                        notification.ClaimedAt = null;
                        notification.LeaseUntil = null;
                        notification.LastFailure = "No matching employee records were available";
                    }
                    await context.SaveChangesAsync(cancellationToken);
                }

                if (supersededNotifications.Count > 0)
                {
                    foreach (var notification in supersededNotifications)
                    {
                        if (notification.DeliveryStatus == "Sent" || notification.EmailSentAt.HasValue)
                            continue;
                        notification.DeliveryStatus = "Superseded";
                        notification.ClaimId = null;
                        notification.ClaimedAt = null;
                        notification.LeaseUntil = null;
                        notification.LastFailure = "Superseded by permit expiry date change";
                    }
                    await context.SaveChangesAsync(cancellationToken);
                }

                if (resolvedNotifications.Count == 0)
                    continue;

                // Re-read immediately before rendering/sending. AsNoTracking bypasses any
                // employee instances already tracked by the scan's DbContext.
                var currentEmployees = await context.Employees.AsNoTracking()
                    .Where(employee => resolvedEmployeeIds.Contains(employee.Id))
                    .ToDictionaryAsync(employee => employee.Id, cancellationToken);
                var stillValidNotifications = new List<Notification>();
                var stillValidEmployeeIds = new HashSet<Guid>();
                foreach (var notification in resolvedNotifications)
                {
                    var key = TryParseVisaExpiryKey(notification.DeduplicationKey);
                    if (key.HasValue && currentEmployees.TryGetValue(key.Value.EmployeeId, out var employee) &&
                        employee.PermitExpiryDate == key.Value.ExpiryDate &&
                        key.Value.EventName == eventName &&
                        PermitExpiryRangeResolver.ResolveNotificationEvent(employee.PermitExpiryDate, today) == key.Value.EventName &&
                        notification.DeliveryStatus == "Processing" && notification.ClaimId == claimId)
                    {
                        stillValidNotifications.Add(notification);
                        stillValidEmployeeIds.Add(employee.Id);
                    }
                    else if (key.HasValue && currentEmployees.ContainsKey(key.Value.EmployeeId))
                    {
                        notification.DeliveryStatus = "Superseded";
                        notification.ClaimId = null;
                        notification.ClaimedAt = null;
                        notification.LeaseUntil = null;
                        notification.LastFailure = "Superseded by permit expiry date change";
                    }
                    else
                    {
                        notification.DeliveryStatus = "Pending";
                        notification.ClaimId = null;
                        notification.ClaimedAt = null;
                        notification.LeaseUntil = null;
                        notification.LastFailure = "No matching employee records were available";
                    }
                }
                if (stillValidNotifications.Count != resolvedNotifications.Count)
                    await context.SaveChangesAsync(cancellationToken);
                resolvedNotifications = stillValidNotifications;
                employeesForEmail = currentEmployees.Values
                    .Where(employee => stillValidEmployeeIds.Contains(employee.Id)).ToList();
                if (resolvedNotifications.Count == 0)
                    continue;

                emailAttemptCount++;
                var subject = eventName switch
                {
                    "31-60" => "Visa Expiry Reminder: 31–60 Days",
                    "15-30" => "Visa Expiry Reminder: 15–30 Days",
                    "1-14" => "Urgent Visa Expiry Reminder: 1–14 Days",
                    "expired-today" => "Permit Expired Today",
                    _ => "Permit expiry notification"
                };
                var emailSent = await TrySendEmailAsync(
                    user.Id,
                    user.Email,
                    subject,
                    () => eventName == "expired-today"
                        ? BuildExpiredTodayEmail(employeesForEmail)
                        : BuildRangeVisaExpiryEmail(eventName, today, employeesForEmail),
                    $"visa-expiry-{eventName}",
                    cancellationToken);

                if (emailSent)
                {
                    var sentAt = DateTimeOffset.UtcNow;
                    foreach (var notification in resolvedNotifications)
                    {
                        notification.DeliveryStatus = "Sent";
                        notification.EmailSentAt = sentAt;
                        notification.LastFailure = null;
                        notification.ClaimId = null;
                        notification.LeaseUntil = null;
                    }
                    emailSentCount++;
                }
                else
                {
                    foreach (var notification in resolvedNotifications)
                    {
                        notification.DeliveryStatus = "Failed";
                        notification.FailureCount++;
                        notification.LastFailure = "Email delivery failed";
                        notification.ClaimId = null;
                        notification.LeaseUntil = null;
                    }
                    emailFailureCount++;
                }
                await context.SaveChangesAsync(cancellationToken);
            }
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

    private async Task<bool> EnsureVisaExpiryNotificationAsync(
        Employee employee,
        ApplicationUser user,
        string eventName,
        string key,
        CancellationToken cancellationToken)
    {
        var previousNotifications = await context.Set<Notification>()
            .Where(notification =>
                notification.UserId == user.Id &&
                notification.DeduplicationKey.StartsWith($"visa-expiry:{employee.Id}:") &&
                notification.DeduplicationKey != key)
            .ToListAsync(cancellationToken);
        var supersededChanged = false;
        foreach (var previousNotification in previousNotifications)
        {
            if (previousNotification.DeliveryStatus == "Superseded" ||
                previousNotification.DeliveryStatus == "Sent" ||
                previousNotification.EmailSentAt.HasValue)
                continue;

            previousNotification.DeliveryStatus = "Superseded";
            previousNotification.ClaimId = null;
            previousNotification.ClaimedAt = null;
            previousNotification.LeaseUntil = null;
            previousNotification.LastFailure = "Superseded by permit expiry date change";
            supersededChanged = true;
        }
        if (supersededChanged)
            await context.SaveChangesAsync(cancellationToken);

        var existing = await context.Set<Notification>().FirstOrDefaultAsync(
            notification => notification.DeduplicationKey == key,
            cancellationToken);
        if (existing is not null)
            return false;

        var oldDay = eventName switch
        {
            "31-60" => "60",
            "15-30" => "30",
            "1-14" => "14",
            _ => null
        };
        Notification? compatibleExisting = null;
        if (oldDay is not null)
        {
            var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:{oldDay}:{user.Id}";
            compatibleExisting = await context.Set<Notification>().FirstOrDefaultAsync(
                notification => notification.DeduplicationKey == oldKey,
                cancellationToken);
        }

        var compatibleSent = compatibleExisting is not null &&
            (compatibleExisting.EmailSentAt.HasValue || compatibleExisting.DeliveryStatus == "Sent");
        var notification = NewNotification(
            user.Id,
            eventName == "expired-today" ? "VisaExpiredToday" : "VisaExpiry",
            eventName == "expired-today" ? "Permit Expired Today" : $"Permit expires in {eventName} days",
            $"{employee.FullName} ({employee.EmployeeId}) has a permit expiring on {employee.PermitExpiryDate:yyyy-MM-dd}.",
            key);
        if (compatibleSent)
        {
            notification.DeliveryStatus = "Sent";
            notification.EmailSentAt = compatibleExisting!.EmailSentAt;
        }

        context.Add(notification);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
        {
            if (!IsNotificationDeduplicationKeyViolation(exception))
                throw;

            context.Entry(notification).State = EntityState.Detached;
            if (await HasDeduplicationKeyAsync(key, cancellationToken))
                return false;

            throw;
        }
    }

    internal static bool IsNotificationDeduplicationKeyViolation(DbUpdateException exception)
    {
        var postgresException = exception.GetBaseException() as PostgresException;
        return postgresException?.SqlState == PostgresErrorCodes.UniqueViolation &&
            postgresException.ConstraintName == "IX_Notifications_DeduplicationKey";
    }

    private async Task<bool> HasDeduplicationKeyAsync(string key, CancellationToken cancellationToken) =>
        await context.Set<Notification>().AsNoTracking().AnyAsync(
            notification => notification.DeduplicationKey == key,
            cancellationToken);

    private async Task<Guid?> ClaimPendingVisaExpiryNotificationsAsync(
        string userId,
        string eventName,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var lockKey = $"visa-expiry-claim:{userId}:{eventName}";
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))",
            cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var leaseUntil = now.AddMinutes(15);
        var candidates = await context.Set<Notification>()
            .Where(notification =>
                notification.UserId == userId &&
                notification.DeduplicationKey.EndsWith($":{eventName}:{userId}"))
            .ToListAsync(cancellationToken);
        var eligible = candidates.Where(notification =>
                notification.DeliveryStatus == "Pending" ||
                notification.DeliveryStatus == "Failed" ||
                (notification.DeliveryStatus == "Processing" &&
                 (!notification.LeaseUntil.HasValue || notification.LeaseUntil <= now)))
            .ToList();

        var employeeIds = eligible
            .Select(notification => TryParseVisaExpiryKey(notification.DeduplicationKey)?.EmployeeId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToHashSet();
        var employees = await context.Employees
            .AsNoTracking()
            .Where(employee => employeeIds.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, cancellationToken);
        var superseded = new List<Notification>();
        var claimable = new List<Notification>();
        foreach (var notification in eligible)
        {
            var key = TryParseVisaExpiryKey(notification.DeduplicationKey);
            if (!key.HasValue)
            {
                claimable.Add(notification);
                continue;
            }
            if (!employees.TryGetValue(key.Value.EmployeeId, out var employee))
            {
                claimable.Add(notification);
                continue;
            }

            var currentEvent = PermitExpiryRangeResolver.ResolveNotificationEvent(employee.PermitExpiryDate, today);
            if (employee.PermitExpiryDate == key.Value.ExpiryDate &&
                key.Value.EventName == eventName &&
                currentEvent == eventName)
            {
                claimable.Add(notification);
            }
            else
            {
                superseded.Add(notification);
            }
        }

        foreach (var notification in superseded)
        {
            notification.DeliveryStatus = "Superseded";
            notification.ClaimId = null;
            notification.ClaimedAt = null;
            notification.LeaseUntil = null;
            notification.LastFailure = "Superseded by permit expiry date change";
        }
        if (superseded.Count > 0)
            await context.SaveChangesAsync(cancellationToken);

        eligible = claimable;
        if (eligible.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var claimId = Guid.NewGuid();
        foreach (var notification in eligible)
        {
            notification.DeliveryStatus = "Processing";
            notification.ClaimId = claimId;
            notification.ClaimedAt = now;
            notification.LeaseUntil = leaseUntil;
            notification.LastAttemptAt = now;
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return claimId;
    }

    private static (Guid EmployeeId, DateOnly ExpiryDate, string EventName)? TryParseVisaExpiryKey(
        string deduplicationKey)
    {
        var segments = deduplicationKey.Split(':', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 4 &&
            segments[0] == "visa-expiry" &&
            Guid.TryParse(segments[1], out var employeeId) &&
            DateOnly.TryParseExact(segments[2], "yyyy-MM-dd", out var expiryDate)
            ? (employeeId, expiryDate, segments[3])
            : null;
    }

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

    private string BuildRangeVisaExpiryEmail(string eventName, DateOnly today, IEnumerable<Employee> employees)
    {
        var range = eventName switch
        {
            "31-60" => "31–60 days",
            "15-30" => "15–30 days",
            "1-14" => "1–14 days",
            _ => "upcoming"
        };
        var employeeList = employees.ToList();
        var description = $"The following employee(s) have permits in the {range} notification range.";
        foreach (var employee in employeeList)
        {
            var daysRemaining = employee.PermitExpiryDate!.Value.DayNumber - today.DayNumber;
            description += $" {employee.FullName} has {daysRemaining} day{(daysRemaining == 1 ? "" : "s")} remaining.";
        }
        return BuildPermitEmail($"Visa Expiry Reminder: {range}", description, employeeList, "employees");
    }

    private string BuildExpiredTodayEmail(IEnumerable<Employee> employees) =>
        BuildPermitEmail(
            "Permit Expired Today",
            "The following employee(s) have permits that expire today. Please review their permit status.",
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
