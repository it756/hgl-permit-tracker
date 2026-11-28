using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;

public record CreateEmployeeCommand(
    string FullName,
    Sex Sex,
    PermitType PermitType,
    DateOnly? PermitExpiryDate,
    Subsidiary Subsidiary,
    string? Qualifications,
    RenewalDecision? RenewalDecision,
    string CreatedByUserId,
    string? EmployeeId = null
) : IRequest<Result<EmployeeDto>>;