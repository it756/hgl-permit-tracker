using System.Diagnostics;
using System.Reflection;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EmployeeVisaManagement.Application.Behaviors;

public interface IFailureLoggedByOperationHandler { }

public sealed class OperationLoggingBehavior<TRequest, TResponse>(ILogger<OperationLoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const string FailureLoggedMarker = "EmployeeVisaManagement.OperationFailureLogged";

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var operationName = typeof(TRequest).Name;
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            var response = await next();
            var elapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            var succeeded = TryGetSuccess(response);
            var failureCount = TryGetFailureCount(response);
            var outcome = succeeded switch
            {
                true => "Succeeded",
                false => "Rejected",
                null => "Completed"
            };

            if (succeeded == false && request is not IFailureLoggedByOperationHandler)
            {
                logger.LogWarning(
                    "{EventName} {OperationName} completed with {Outcome} in {DurationMs:0.000} ms and {FailureCount} validation failures",
                    "Application.Operation.Completed", operationName, outcome, elapsedMs, failureCount);
            }
            else
            {
                logger.LogInformation(
                    "{EventName} {OperationName} completed with {Outcome} in {DurationMs:0.000} ms and {FailureCount} validation failures",
                    "Application.Operation.Completed", operationName, outcome, elapsedMs, failureCount);
            }

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "{EventName} {OperationName} was cancelled after {DurationMs:0.000} ms",
                "Application.Operation.Cancelled", operationName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            exception.Data[FailureLoggedMarker] = true;
            logger.LogError(
                "{EventName} {OperationName} failed after {DurationMs:0.000} ms with {ExceptionType}; stack trace: {StackTrace}",
                "Application.Operation.Failed", operationName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                exception.GetType().FullName, exception.StackTrace);
            throw;
        }
    }

    public static bool WasFailureLogged(Exception exception) =>
        exception.Data.Contains(FailureLoggedMarker);

    private static bool? TryGetSuccess(TResponse response)
    {
        var property = response?.GetType().GetProperty("IsSuccess", BindingFlags.Instance | BindingFlags.Public);
        return property?.PropertyType == typeof(bool)
            ? (bool?)property.GetValue(response)
            : null;
    }

    private static int? TryGetFailureCount(TResponse response)
    {
        var property = response?.GetType().GetProperty("Errors", BindingFlags.Instance | BindingFlags.Public);
        return property?.GetValue(response) is System.Collections.ICollection failures
            ? failures.Count
            : null;
    }
}
