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
}
