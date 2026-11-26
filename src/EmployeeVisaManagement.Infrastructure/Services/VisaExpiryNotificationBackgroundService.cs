using EmployeeVisaManagement.Application.Interfaces;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class VisaExpiryNotificationBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<VisaExpiryNotificationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ProcessOnceAsync(stoppingToken);
        using var timer = new PeriodicTimer(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await ProcessOnceAsync(stoppingToken);
    }

    private async Task ProcessOnceAsync(CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        using var activity = new Activity("EmployeeVisaManagement.VisaExpiryNotifications").Start();
        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["UserId"] = "system",
            ["ClientIp"] = "system"
        });
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            await notifications.ProcessVisaExpiryRemindersAsync(today, cancellationToken);
            logger.LogInformation(
                "{EventName} completed with {Outcome} in {DurationMs:0.000} ms for {ProcessingDateUtc}",
                "Background.VisaExpiryNotifications.Completed", "Processed",
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, today);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            logger.LogError(
                "{EventName} failed after {DurationMs:0.000} ms with {ExceptionType}; stack trace: {StackTrace}",
                "Background.VisaExpiryNotifications.Failed", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                exception.GetType().FullName, exception.StackTrace);
        }
    }
}
