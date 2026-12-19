namespace EmployeeVisaManagement.Domain.Entities;

public sealed class Notification
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string DeduplicationKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? EmailSentAt { get; set; }
    public string DeliveryStatus { get; set; } = "Pending";
    public DateTimeOffset? LastAttemptAt { get; set; }
    public int FailureCount { get; set; }
    public string? LastFailure { get; set; }
    public Guid? ClaimId { get; set; }
    public DateTimeOffset? ClaimedAt { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
}
