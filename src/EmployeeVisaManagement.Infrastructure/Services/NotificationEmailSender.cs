using MailKit.Net.Smtp;
using MailKit.Security;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class NotificationEmailSender(
    IOptions<NotificationEmailOptions> options,
    ILogger<NotificationEmailSender> logger)
    : EmployeeVisaManagement.Application.Interfaces.INotificationEmailSender
{
    public async Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.SmtpServer) || string.IsNullOrWhiteSpace(settings.SenderEmail))
            throw new InvalidOperationException("Notification email is not configured. Set EmailSettings:SmtpServer and EmailSettings:SenderEmail.");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.SenderName, settings.SenderEmail));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = body };

        using var client = new SmtpClient();
        var socketOptions = settings.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.SmtpServer, settings.Port, socketOptions, cancellationToken);
        if (!string.IsNullOrWhiteSpace(settings.UserName))
            await client.AuthenticateAsync(settings.UserName, settings.Password, cancellationToken);
        await client.SendAsync(new SmtpSendRequest(message, message.From.Mailboxes.First(), message.To.Mailboxes), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation(
            "{EventName} completed with {Outcome} in {DurationMs:0.000} ms",
            "Integration.Email.Send.Completed", "Succeeded", Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
    }
}
