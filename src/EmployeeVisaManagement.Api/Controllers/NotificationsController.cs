using System.Security.Claims;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize]
public sealed class NotificationsController(INotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] bool? isRead, [FromQuery] int count = 50, CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var items = await notifications.GetForUserAsync(userId, isRead, count, cancellationToken);
        return Ok(ApiResponse<List<NotificationDto>>.Success(items.Select(NotificationDto.From).ToList(), "Notifications retrieved."));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var count = await notifications.GetUnreadCountAsync(userId, cancellationToken);
        return Ok(ApiResponse<int>.Success(count, "Unread notification count retrieved."));
    }

    [HttpPatch("{id:guid}/read")]
    public Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken) => SetReadState(id, true, cancellationToken);

    [HttpPatch("{id:guid}/unread")]
    public Task<IActionResult> MarkUnread(Guid id, CancellationToken cancellationToken) => SetReadState(id, false, cancellationToken);

    [HttpPost("mark-all-read")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var count = await notifications.MarkAllReadAsync(userId, cancellationToken);
        return Ok(ApiResponse<int>.Success(count, "Notifications marked as read."));
    }

    [HttpPost("visa-expiry/scan-now")]
    [Authorize(Roles = "Admin HR")]
    public async Task<IActionResult> RunVisaExpiryScanNow(CancellationToken cancellationToken)
    {
        var result = await notifications.ProcessVisaExpiryRemindersAsync(
            DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);
        return Ok(ApiResponse<VisaExpiryReminderScanResult>.Success(
            result, "Visa expiry reminder scan completed."));
    }

    private async Task<IActionResult> SetReadState(Guid id, bool isRead, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var found = await notifications.SetReadStateAsync(id, userId, isRead, cancellationToken);
        return found ? NoContent() : NotFound();
    }
}

public sealed record NotificationDto(Guid Id, string Type, string Title, string Message, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt)
{
    public static NotificationDto From(Notification notification) => new(
        notification.Id, notification.Type, notification.Title, notification.Message,
        notification.CreatedAt, notification.ReadAt);
}
