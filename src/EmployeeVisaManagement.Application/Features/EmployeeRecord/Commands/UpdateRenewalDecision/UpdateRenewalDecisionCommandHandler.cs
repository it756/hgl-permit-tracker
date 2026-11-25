using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateRenewalDecision;

public class UpdateRenewalDecisionCommandHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<UpdateRenewalDecisionCommand, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(
        UpdateRenewalDecisionCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (employee is null)
            return Result<EmployeeDto>.Fail("Employee Not Found");

        if (!Enum.IsDefined(request.RenewalDecision))
            return Result<EmployeeDto>.Fail("Invalid Renewal Decision");

        employee.RenewalDecision = request.RenewalDecision;
        employee.UpdatedByUserId = request.UpdatedByUserId;
        employee.UpdatedAt = DateTimeOffset.UtcNow;

        await employeeRepository.UpdateAsync(
            employee,
            cancellationToken);

        return Result<EmployeeDto>.Success(new EmployeeDto
        {
            Id = employee.Id,
            FullName = employee.FullName,
            Sex = employee.Sex,
            PermitType = employee.PermitType,
            PermitExpiryDate = employee.PermitExpiryDate,
            Subsidiary = employee.Subsidiary,
            Qualifications = employee.Qualifications,
            RenewalDecision = employee.RenewalDecision,
            CreatedAt = employee.CreatedAt
        });

    }
}
