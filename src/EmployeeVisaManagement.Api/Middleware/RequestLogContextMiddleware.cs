using System.Diagnostics;
using System.Security.Claims;
using Serilog.Context;

namespace EmployeeVisaManagement.Api.Middleware;

public sealed class RequestLogContextMiddleware(
    RequestDelegate next,
    ILogger<RequestLogContextMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var startedAt = Stopwatch.GetTimestamp();

        var method = context.Request.Method;
        var route = context.Request.Path.Value ?? "/";
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
        var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

        using (LogContext.PushProperty("ClientIp", clientIp))
        using (LogContext.PushProperty("UserId", userId))
        using (LogContext.PushProperty("TraceId", traceId))
        {
            try
            {
                await next(context);
            }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "{EventName} {Method} {Route} {StatusCode} {DurationMs:0.0}",
                "Request.Failed",
                method,
                route,
                500,
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);

            throw;
        }

            var statusCode = context.Response.StatusCode;
            var duration = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

            if (statusCode >= 500)
            {
                logger.LogError(
                    "{EventName} {Method} {Route} {StatusCode} {DurationMs:0.0}",
                    "Request.Failed",
                    method,
                    route,
                    statusCode,
                    duration);
            }
            else if (statusCode >= 400)
            {
                logger.LogWarning(
                    "{EventName} {Method} {Route} {StatusCode} {DurationMs:0.0}",
                    "Request.Rejected",
                    method,
                    route,
                    statusCode,
                    duration);
            }
            else
            {
                logger.LogInformation(
                    "{EventName} {Method} {Route} {StatusCode} {DurationMs:0.0}",
                    "Request.Completed",
                    method,
                    route,
                    statusCode,
                    duration);
            }
        }
    }
}
