using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.DTOs;

public class EmployeeDto
{
    public Guid Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public Sex Sex { get; set; }

    public PermitType PermitType { get; set; }

    public DateOnly? PermitExpiryDate { get; set; }

    public Subsidiary Subsidiary { get; set; }

    public RenewalDecision? RenewalDecision { get; set; }

    public string? Qualifications { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}