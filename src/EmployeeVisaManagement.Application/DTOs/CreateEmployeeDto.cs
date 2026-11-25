using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.DTOs;

public class CreateEmployeeDto
{
    public string FullName { get; set; } = string.Empty;

    public Sex Sex { get; set; }

    public PermitType PermitType { get; set; }

    public DateOnly? PermitExpiryDate { get; set; }

    public Subsidiary Subsidiary { get; set; }

    public string? Qualifications { get; set; } = string.Empty;
}

public record EmployeeRequest(
    string FullName,
    Sex Sex,
    PermitType PermitType,
    DateOnly? PermitExpiryDate,
    Subsidiary Subsidiary,
    string? Qualifications,
    RenewalDecision? RenewalDecision
);

public record UpdateRenewalDecisionRequest(
    RenewalDecision RenewalDecision
);