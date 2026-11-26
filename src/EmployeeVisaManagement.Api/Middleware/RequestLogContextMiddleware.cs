using System.Diagnostics;
using System.Security.Claims;
using Serilog.Context;

namespace EmployeeVisaManagement.Api.Middleware;

public sealed class RequestLogContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

        using (LogContext.PushProperty("ClientIp", clientIp))
        using (LogContext.PushProperty("UserId", userId))
        {
            if (Activity.Current is null)
            {
                using (LogContext.PushProperty("TraceId", context.TraceIdentifier))
                    await next(context);
            }
            else
            {
                await next(context);
            }
        }
    }
}
