using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateRenewalDecision;

public record UpdateRenewalDecisionCommand(
    Guid Id,
    RenewalDecision RenewalDecision,
    string UpdatedByUserId
) : IRequest<Result<EmployeeVisaManagement.Application.DTOs.EmployeeDto>>;