using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Json;

namespace EmployeeVisaManagement.Api.Logging;

public sealed class UtcJsonFormatter : ITextFormatter
{
    private readonly JsonFormatter _formatter = new(renderMessage: true);

    public void Format(LogEvent logEvent, TextWriter output)
    {
        var utcEvent = new LogEvent(
            logEvent.Timestamp.ToUniversalTime(),
            logEvent.Level,
            logEvent.Exception,
            logEvent.MessageTemplate,
            logEvent.Properties.Select(property => new LogEventProperty(property.Key, property.Value)),
            logEvent.TraceId ?? default,
            logEvent.SpanId ?? default);
        _formatter.Format(utcEvent, output);
    }
}
