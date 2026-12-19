using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Repositories;
using EmployeeVisaManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EmployeeVisaManagement.Tests;

[Collection(PostgreSqlSequenceCollection.Name)]
public sealed class VisaExpiryNotificationWorkflowPostgreSqlTests
{
    [PostgreSqlFact]
    public async Task Pending_old_expiry_is_superseded_after_expiry_date_changes()
    {
        var cs = await InitializeAsync();
        await using var db = CreateContext(cs);
        var user = await AddUserAsync(db);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(db, user.Id, "PENDING-CHANGE", "Pending", today.AddDays(40));
        var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        db.Notifications.Add(NewVisaNotification(user.Id, oldKey));
        await db.SaveChangesAsync();
        employee.PermitExpiryDate = today.AddDays(20);
        await db.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        await CreateService(db, sender).ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        var old = await db.Notifications.SingleAsync(n => n.DeduplicationKey == oldKey);
        Assert.Equal("Superseded", old.DeliveryStatus);
        Assert.Null(old.ClaimId); Assert.Null(old.ClaimedAt); Assert.Null(old.LeaseUntil);
    }

    [PostgreSqlFact]
    public async Task Expiry_changed_by_sender_after_claim_supersedes_old_record_without_email()
    {
        var cs = await InitializeAsync();
        await using var db = CreateContext(cs);
        var user = await AddUserAsync(db);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(db, user.Id, "POST-CLAIM", "Post Claim", today.AddDays(40));
        var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        var sender = new RecordingEmailSender();
        var service = CreateService(db, sender, async cancellationToken =>
        {
            await using var concurrent = CreateContext(cs);
            var current = await concurrent.Employees.SingleAsync(e => e.Id == employee.Id, cancellationToken);
            current.PermitExpiryDate = today.AddDays(20);
            await concurrent.SaveChangesAsync(cancellationToken);
        });
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Empty(sender.Messages);
        var old = await db.Notifications.SingleAsync(n => n.DeduplicationKey == oldKey);
        Assert.Equal("Superseded", old.DeliveryStatus);
        Assert.Null(old.ClaimId); Assert.Null(old.ClaimedAt); Assert.Null(old.LeaseUntil);
    }

    [PostgreSqlFact]
    public async Task No_longer_qualifying_event_is_superseded_and_never_retried()
    {
        var cs = await InitializeAsync();
        await using var db = CreateContext(cs);
        var user = await AddUserAsync(db);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(db, user.Id, "EVENT-CHANGE", "Event", today.AddDays(40));
        var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        db.Notifications.Add(NewVisaNotification(user.Id, oldKey));
        await db.SaveChangesAsync();
        employee.PermitExpiryDate = today.AddDays(70);
        await db.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(db, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        var old = await db.Notifications.SingleAsync(n => n.DeduplicationKey == oldKey);
        Assert.Equal("Superseded", old.DeliveryStatus);
        Assert.Empty(sender.Messages);
        Assert.Equal(0, sender.Attempts);
    }

    [PostgreSqlFact]
    public async Task Mixed_valid_and_stale_claims_email_only_current_employee()
    {
        var cs = await InitializeAsync();
        await using var db = CreateContext(cs);
        var user = await AddUserAsync(db);
        var today = new DateOnly(2026, 12, 17);
        var valid = await AddEmployeeAsync(db, user.Id, "VALID-MIX", "Valid", today.AddDays(45));
        var stale = await AddEmployeeAsync(db, user.Id, "STALE-MIX", "Stale", today.AddDays(40));
        var staleKey = $"visa-expiry:{stale.Id}:{stale.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        db.Notifications.Add(NewVisaNotification(user.Id, staleKey));
        await db.SaveChangesAsync();
        stale.PermitExpiryDate = today.AddDays(20);
        await db.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        await CreateService(db, sender).ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Equal(2, sender.Messages.Count);
        var oldRangeEmail = Assert.Single(sender.Messages,
            m => m.Subject == "Visa Expiry Reminder: 31\u201360 Days");
        Assert.Contains("VALID-MIX", oldRangeEmail.Body);
        Assert.DoesNotContain("STALE-MIX", oldRangeEmail.Body);
        var newRangeEmail = Assert.Single(sender.Messages,
            m => m.Subject == "Visa Expiry Reminder: 15\u201330 Days");
        Assert.Contains("STALE-MIX", newRangeEmail.Body);
        Assert.Equal("Superseded", (await db.Notifications.SingleAsync(n => n.DeduplicationKey == staleKey)).DeliveryStatus);
    }

    [PostgreSqlFact]
    public async Task Sent_history_remains_sent_when_new_expiry_cycle_is_created()
    {
        var cs = await InitializeAsync();
        await using var db = CreateContext(cs);
        var user = await AddUserAsync(db);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(db, user.Id, "SENT-HISTORY", "History", today.AddDays(40));
        var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        var sent = NewVisaNotification(user.Id, oldKey);
        sent.DeliveryStatus = "Sent"; sent.EmailSentAt = DateTimeOffset.UtcNow;
        db.Notifications.Add(sent); await db.SaveChangesAsync();
        employee.PermitExpiryDate = today.AddDays(20); await db.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        await CreateService(db, sender).ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Equal("Sent", (await db.Notifications.SingleAsync(n => n.DeduplicationKey == oldKey)).DeliveryStatus);
        var newRangeKey =
            $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:15-30:{user.Id}";
        var newNotification = await db.Notifications.SingleAsync(n => n.DeduplicationKey == newRangeKey);
        Assert.Equal("Sent", newNotification.DeliveryStatus);
        Assert.Single(sender.Messages);
        Assert.Equal("Visa Expiry Reminder: 15\u201330 Days", sender.Messages[0].Subject);
    }

    private static Notification NewVisaNotification(string userId, string key) => new()
    {
        Id = Guid.NewGuid(), UserId = userId, Type = "VisaExpiry", Title = "Expiry", Message = "Expiry",
        DeduplicationKey = key, CreatedAt = DateTimeOffset.UtcNow, DeliveryStatus = "Pending"
    };

    [PostgreSqlFact]
    public async Task Consolidates_multiple_employees_and_does_not_resend_completed_work()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(context, user.Id, "EMP-1", "One", today.AddDays(45));
        await AddEmployeeAsync(context, user.Id, "EMP-2", "Two", today.AddDays(40));
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Single(sender.Messages);
        Assert.Contains("EMP-1", sender.Messages[0].Body);
        Assert.Contains("EMP-2", sender.Messages[0].Body);
        Assert.Equal("Visa Expiry Reminder: 31\u201360 Days", sender.Messages[0].Subject);
        Assert.Contains("The following employees have permits expiring in the next 60 days.", sender.Messages[0].Body);
        Assert.DoesNotContain("days remaining", sender.Messages[0].Body);
        Assert.Contains("<th>Employee ID</th>", sender.Messages[0].Body);
        Assert.Contains("<strong>Total Employees:</strong> 2", sender.Messages[0].Body);
        Assert.Contains("Open the employee register", sender.Messages[0].Body);
        Assert.Equal(2, await context.Notifications.CountAsync(item =>
            item.DeliveryStatus == "Sent"));
    }

    [PostgreSqlFact]
    public async Task Groups_different_ranges_separately_and_retries_failed_delivery()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(context, user.Id, "EMP-31", "Thirty One", today.AddDays(31));
        await AddEmployeeAsync(context, user.Id, "EMP-20", "Twenty", today.AddDays(20));
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender { FailFirst = true };
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Equal(2, sender.Attempts);
        var range15Email = Assert.Single(sender.Messages, message => message.Subject == "Visa Expiry Reminder: 15\u201330 Days");
        Assert.Contains("The following employees have permits expiring in the next 30 days.", range15Email.Body);
        Assert.DoesNotContain("days remaining", range15Email.Body);
        Assert.Contains(await context.Notifications.Select(item => item.DeliveryStatus).ToListAsync(),
            status => status == "Failed");

        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Equal(3, sender.Attempts);
        Assert.Equal(2, sender.Messages.Count);
        var range31Email = Assert.Single(sender.Messages, message => message.Subject == "Visa Expiry Reminder: 31\u201360 Days");
        Assert.Contains("The following employees have permits expiring in the next 60 days.", range31Email.Body);
        Assert.DoesNotContain("days remaining", range31Email.Body);
        range15Email = Assert.Single(sender.Messages, message => message.Subject == "Visa Expiry Reminder: 15\u201330 Days");
        Assert.Contains("The following employees have permits expiring in the next 30 days.", range15Email.Body);
        Assert.DoesNotContain("days remaining", range15Email.Body);
        Assert.All(await context.Notifications.ToListAsync(),
            item => Assert.Equal("Sent", item.DeliveryStatus));
    }

    [PostgreSqlFact]
    public async Task New_employee_entering_existing_range_creates_new_consolidated_work()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(context, user.Id, "INITIAL-1", "Initial", today.AddDays(45));
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Single(sender.Messages);

        await AddEmployeeAsync(context, user.Id, "NEW-1", "New Employee", today.AddDays(50));
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Equal(2, sender.Messages.Count);
        Assert.Contains("NEW-1", sender.Messages[1].Body);
        Assert.DoesNotContain("INITIAL-1", sender.Messages[1].Body);
    }

    [PostgreSqlFact]
    public async Task Concurrent_runs_claim_only_one_delivery_work()
    {
        var connectionString = await InitializeAsync();
        await using var firstContext = CreateContext(connectionString);
        await using var secondContext = CreateContext(connectionString);
        var user = await AddUserAsync(firstContext);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(firstContext, user.Id, "CONCURRENT-1", "Concurrent", today.AddDays(40));
        await firstContext.SaveChangesAsync();

        var firstSender = new RecordingEmailSender();
        var secondSender = new RecordingEmailSender();
        var firstService = CreateService(firstContext, firstSender);
        var secondService = CreateService(secondContext, secondSender);

        await Task.WhenAll(
            firstService.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None),
            secondService.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None));

        Assert.Equal(1, firstSender.Messages.Count + secondSender.Messages.Count);
    }

    [PostgreSqlFact]
    public async Task Sends_expiry_day_once_and_never_sends_for_negative_days()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(context, user.Id, "EXP-0", "Today", today);
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Single(sender.Messages);
        Assert.Equal("Permit Expired Today", sender.Messages[0].Subject);

        var employee = await context.Employees.SingleAsync();
        employee.PermitExpiryDate = today.AddDays(-1);
        await context.SaveChangesAsync();
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Single(sender.Messages);
    }

    [PostgreSqlFact]
    public async Task New_expiry_date_starts_a_new_cycle_and_preserves_old_history()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(context, user.Id, "CHANGE-1", "Changed", today.AddDays(30));
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        Assert.Single(sender.Messages);
        var oldNotificationCount = await context.Notifications.CountAsync();

        employee.PermitExpiryDate = today.AddDays(60);
        await context.SaveChangesAsync();
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Equal(2, sender.Messages.Count);
        Assert.True(await context.Notifications.CountAsync() > oldNotificationCount);
    }

    [PostgreSqlFact]
    public async Task Existing_exact_day_history_prevents_rollout_resend()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        var employee = await AddEmployeeAsync(context, user.Id, "LEGACY-1", "Legacy", today.AddDays(60));
        await context.SaveChangesAsync();

        var oldKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:60:{user.Id}";
        context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Permit expires in 60 days",
            Message = "Legacy exact-day notification",
            DeduplicationKey = oldKey,
            CreatedAt = DateTimeOffset.UtcNow,
            DeliveryStatus = "Sent",
            EmailSentAt = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Empty(sender.Messages);
        var rangeKey = $"visa-expiry:{employee.Id}:{employee.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        Assert.True(await context.Notifications.AsNoTracking().AnyAsync(item =>
            item.DeduplicationKey == rangeKey && item.DeliveryStatus == "Sent"));
    }

    [PostgreSqlFact]
    public async Task Orphaned_claim_is_released_to_pending_and_retried()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var key = $"visa-expiry:{Guid.NewGuid():D}:2026-12-31:31-60:{user.Id}";
        context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Permit expires in 31-60 days",
            Message = "Orphaned notification",
            DeduplicationKey = key,
            CreatedAt = DateTimeOffset.UtcNow,
            DeliveryStatus = "Pending"
        });
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(new DateOnly(2026, 12, 17), CancellationToken.None);

        var notification = await context.Notifications.SingleAsync(item =>
            item.DeduplicationKey == key);
        Assert.Equal("Pending", notification.DeliveryStatus);
        Assert.Null(notification.ClaimId);
        Assert.Null(notification.ClaimedAt);
        Assert.Null(notification.LeaseUntil);
        Assert.Empty(sender.Messages);

        await service.ProcessVisaExpiryRemindersAsync(new DateOnly(2026, 12, 17), CancellationToken.None);
        await context.Entry(notification).ReloadAsync();
        Assert.Equal("Pending", notification.DeliveryStatus);
    }

    [PostgreSqlFact]
    public async Task Mixed_claim_sends_only_resolved_employees_and_releases_orphan()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        var validOne = await AddEmployeeAsync(context, user.Id, "MIX-1", "Mixed One", today.AddDays(45));
        var validTwo = await AddEmployeeAsync(context, user.Id, "MIX-2", "Mixed Two", today.AddDays(40));

        var orphanEmployeeId = Guid.NewGuid();
        var orphanKey = $"visa-expiry:{orphanEmployeeId:D}:2026-12-31:31-60:{user.Id}";
        context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Permit expires in 31-60 days",
            Message = "Orphaned notification",
            DeduplicationKey = orphanKey,
            CreatedAt = DateTimeOffset.UtcNow,
            DeliveryStatus = "Pending"
        });
        await context.SaveChangesAsync();

        var sender = new RecordingEmailSender();
        var service = CreateService(context, sender);
        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);

        Assert.Single(sender.Messages);
        Assert.Contains("MIX-1", sender.Messages[0].Body);
        Assert.Contains("MIX-2", sender.Messages[0].Body);
        Assert.DoesNotContain(orphanEmployeeId.ToString("D"), sender.Messages[0].Body);

        var validOneKey = $"visa-expiry:{validOne.Id}:{validOne.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        var validTwoKey = $"visa-expiry:{validTwo.Id}:{validTwo.PermitExpiryDate:yyyy-MM-dd}:31-60:{user.Id}";
        Assert.Equal("Sent", (await context.Notifications.SingleAsync(item =>
            item.DeduplicationKey == validOneKey)).DeliveryStatus);
        Assert.Equal("Sent", (await context.Notifications.SingleAsync(item =>
            item.DeduplicationKey == validTwoKey)).DeliveryStatus);

        var orphan = await context.Notifications.SingleAsync(item =>
            item.DeduplicationKey == orphanKey);
        Assert.Equal("Pending", orphan.DeliveryStatus);
        Assert.Null(orphan.ClaimId);
        Assert.Null(orphan.ClaimedAt);
        Assert.Null(orphan.LeaseUntil);
        Assert.Equal("No matching employee records were available", orphan.LastFailure);

        await service.ProcessVisaExpiryRemindersAsync(today, CancellationToken.None);
        await context.Entry(orphan).ReloadAsync();
        Assert.Equal("Pending", orphan.DeliveryStatus);
        Assert.Null(orphan.ClaimId);
    }

    [PostgreSqlFact]
    public async Task Deduplication_conflict_is_recognized_but_primary_key_conflict_is_not()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var sharedKey = $"visa-expiry:{Guid.NewGuid():D}:2026-12-31:31-60:{user.Id}";
        context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Existing",
            Message = "Existing",
            DeduplicationKey = sharedKey,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();

        context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Conflict",
            Message = "Conflict",
            DeduplicationKey = sharedKey,
            CreatedAt = DateTimeOffset.UtcNow
        });
        var deduplicationConflict = await Assert.ThrowsAsync<DbUpdateException>(() =>
            context.SaveChangesAsync());
        Assert.True(NotificationService.IsNotificationDeduplicationKeyViolation(deduplicationConflict));

        var existing = await context.Notifications.AsNoTracking().FirstAsync();
        context.ChangeTracker.Clear();
        context.Notifications.Add(new Notification
        {
            Id = existing.Id,
            UserId = user.Id,
            Type = "VisaExpiry",
            Title = "Primary key conflict",
            Message = "Primary key conflict",
            DeduplicationKey = $"different-key:{Guid.NewGuid():D}",
            CreatedAt = DateTimeOffset.UtcNow
        });
        var primaryKeyConflict = await Assert.ThrowsAsync<DbUpdateException>(() =>
            context.SaveChangesAsync());
        Assert.False(NotificationService.IsNotificationDeduplicationKeyViolation(primaryKeyConflict));
    }

    [PostgreSqlFact]
    public async Task Dashboard_repository_returns_inclusive_ranges_and_filters()
    {
        var connectionString = await InitializeAsync();
        await using var context = CreateContext(connectionString);
        var user = await AddUserAsync(context);
        var today = new DateOnly(2026, 12, 17);
        await AddEmployeeAsync(context, user.Id, "RANGE-14", "Range14", today.AddDays(14));
        await AddEmployeeAsync(context, user.Id, "RANGE-15", "Range15", today.AddDays(15));
        await AddEmployeeAsync(context, user.Id, "RANGE-30", "Range30", today.AddDays(30));
        await AddEmployeeAsync(context, user.Id, "RANGE-31", "Range31", today.AddDays(31));
        await AddEmployeeAsync(context, user.Id, "RANGE-60", "Range60", today.AddDays(60));
        await AddEmployeeAsync(context, user.Id, "RANGE-61", "Range61", today.AddDays(61));
        await AddEmployeeAsync(context, user.Id, "EXPIRED", "Expired", today.AddDays(-1));
        await AddEmployeeAsync(context, user.Id, "TODAY", "Today", today);
        await AddEmployeeAsync(context, user.Id, "NO-DATE", "NoDate", null);
        await context.SaveChangesAsync();

        var repository = new EmployeeRepository(context);
        var summary = await repository.GetDashboardSummaryAsync(today, CancellationToken.None);
        Assert.Equal(1, summary.ExpiringIn1To14Days);
        Assert.Equal(2, summary.ExpiringIn15To30Days);
        Assert.Equal(2, summary.ExpiringIn31To60Days);

        var (oneTo14, count14) = await repository.GetPagedAsync(
            1, 100, null, null, PermitExpiryRange.Days1To14, today, CancellationToken.None);
        Assert.Equal(1, count14);
        Assert.Single(oneTo14);
    }

    private static NotificationService CreateService(
        ApplicationDbContext context,
        INotificationEmailSender sender,
        Func<CancellationToken, Task>? afterClaim = null) =>
        new(context, sender, Options.Create(new NotificationEmailOptions()),
            NullLogger<NotificationService>.Instance, afterClaim);

    private static ApplicationDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options);

    private static async Task<string> InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("EMPLOYEEVISA_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("PostgreSQL test database is required.");
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();
        await context.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM public."AuditLogs";
            DELETE FROM public."Notifications";
            DELETE FROM public."EmployeeSheetProposals";
            DELETE FROM public."EmployeeSheetSyncRuns";
            DELETE FROM identity."RefreshToken";
            DELETE FROM public."Employees";
            DELETE FROM identity."AspNetUsers";
            """);
        return connectionString;
    }

    private static async Task<ApplicationUser> AddUserAsync(ApplicationDbContext context)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"user-{Guid.NewGuid():N}",
            Email = $"user-{Guid.NewGuid():N}@example.test",
            FullName = "Test HR",
            EnableNotifications = true,
            Initials = "TH",
            CreatedAt = DateTime.UtcNow
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task<Employee> AddEmployeeAsync(
        ApplicationDbContext context,
        string userId,
        string employeeId,
        string name,
        DateOnly? expiryDate)
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            FullName = name,
            Sex = Sex.Male,
            PermitType = PermitType.EmploymentPermit,
            PermitExpiryDate = expiryDate,
            Subsidiary = Subsidiary.HarvestGroup,
            RenewalDecision = RenewalDecision.Pending,
            CreatedByUserId = userId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        context.Employees.Add(employee);
        await context.SaveChangesAsync();
        return employee;
    }

    private sealed class RecordingEmailSender : INotificationEmailSender
    {
        public bool FailFirst { get; init; }
        public int Attempts { get; private set; }
        public List<(string Subject, string Body)> Messages { get; } = [];

        public Task SendAsync(
            string recipient,
            string subject,
            string body,
            CancellationToken cancellationToken)
        {
            Attempts++;
            if (FailFirst && Attempts == 1)
                throw new InvalidOperationException("Test email failure.");
            Messages.Add((subject, body));
            return Task.CompletedTask;
        }
    }
}
