namespace EmployeeVisaManagement.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; set; }

    // The entity that was affected, e.g. Employee or AppraisalReport
    public string EntityType { get; set; } = string.Empty;

    // The ID of the affected record
    public string EntityId { get; set; } = string.Empty;

    // The action performed, e.g. Created, Updated, Deleted
    public string Action { get; set; } = string.Empty;

    // The HR user who performed the action
    public string PerformedByUserId { get; set; } = string.Empty;

    public DateTimeOffset PerformedAt { get; set; }

    // JSON containing the old and new values of changed fields
    public string? Changes { get; set; }
}