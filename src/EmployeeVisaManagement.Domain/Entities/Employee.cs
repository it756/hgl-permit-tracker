using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Domain.Entities;

public class Employee
{
    public Guid Id { get; set; }

    public string EmployeeId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public Sex Sex { get; set; }

    public PermitType PermitType { get; set; }

    public DateOnly? PermitExpiryDate { get; set; }

    public Subsidiary Subsidiary { get; set; }

    public RenewalDecision? RenewalDecision { get; set; }
    = EmployeeVisaManagement.Domain.Enums.RenewalDecision.Pending;

    public string? Qualifications { get; set; }
    // Audit metadata
    public string CreatedByUserId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public string? UpdatedByUserId { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public string? ArchivedByUserId { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public void Archive(string userId, DateTimeOffset archivedAt)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("An archiving user is required.", nameof(userId));

        if (ArchivedAt.HasValue)
            return;

        ArchivedByUserId = userId;
        ArchivedAt = archivedAt;
        UpdatedByUserId = userId;
        UpdatedAt = archivedAt;
    }

    public void Unarchive(string userId, DateTimeOffset unarchivedAt)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("An unarchiving user is required.", nameof(userId));

        if (!ArchivedAt.HasValue)
            throw new InvalidOperationException("Employee is not archived.");

        ArchivedByUserId = null;
        ArchivedAt = null;
        UpdatedByUserId = userId;
        UpdatedAt = unarchivedAt;
    }
}
