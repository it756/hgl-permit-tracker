using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.CheckEmployeeSheetSync;
using EmployeeVisaManagement.Application.Behaviors;
using EmployeeVisaManagement.Domain.Enums;
using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class EmployeeSheetSyncBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<EmployeeSheetSyncBackgroundService> logger)
    : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var startedAt = Stopwatch.GetTimestamp();
            using var activity = new Activity("EmployeeVisaManagement.GoogleSheetsSync").Start();
            using var logScope = logger.BeginScope(new Dictionary<string, object>
            {
                ["UserId"] = "system",
                ["ClientIp"] = "system"
            });
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var result = await sender.Send(
                    new CheckEmployeeSheetSyncCommand(EmployeeSheetSyncTrigger.Scheduled, null),
                    stoppingToken);
                if (!result.IsSuccess)
                {
                    continue;
                }

                var preview = result.Value!;
                logger.LogInformation(
                    "{EventName} completed with {Outcome} in {DurationMs:0.000} ms. Proposals created: {CreatedProposalCount}; flagged: {FlaggedProposalCount}; modified: {ModifiedCount}; unchanged: {UnchangedCount}; unmatched: {UnmatchedCount}; missing: {MissingCount}; invalid: {InvalidCount}; duplicates: {DuplicateCount}",
                    "Background.GoogleSheetsSync.Completed",
                    "Processed",
                    Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                    preview.CreatedProposalCount,
                    preview.FlaggedForReviewCount,
                    preview.ModifiedCount,
                    preview.UnchangedCount,
                    preview.UnmatchedCount,
                    preview.MissingEmployees.Count,
                    preview.InvalidCount,
                    preview.DuplicateCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                if (OperationLoggingBehavior<object, object>.WasFailureLogged(exception))
                    continue;

                logger.LogError(
                    "{EventName} failed after {DurationMs:0.000} ms with {ExceptionType}; stack trace: {StackTrace}",
                    "Background.GoogleSheetsSync.Failed", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                    exception.GetType().FullName, exception.StackTrace);
            }
        }
    }
}
