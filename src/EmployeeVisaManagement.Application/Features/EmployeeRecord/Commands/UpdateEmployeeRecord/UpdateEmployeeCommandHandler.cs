using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateEmployeeRecord;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateEmployeeRecord;

public class UpdateEmployeeCommandHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<UpdateEmployeeCommand, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(
        UpdateEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (employee is null)
            return Result<EmployeeDto>.Fail("Employee Not Found");

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.FullName))
            errors.Add("Full Name is required.");

        if (!Enum.IsDefined(request.Sex))
            errors.Add("Invalid Sex.");

        if (!Enum.IsDefined(request.PermitType))
            errors.Add("Invalid Permit Type.");

        if (!Enum.IsDefined(request.Subsidiary))
            errors.Add("Invalid Subsidiary.");

        if (request.RenewalDecision.HasValue &&
            !Enum.IsDefined(request.RenewalDecision.Value))
            errors.Add("Invalid Renewal Decision.");

        if (errors.Count > 0)
            return Result<EmployeeDto>.Fail(errors);

        employee.FullName = request.FullName.Trim();
        employee.Sex = request.Sex;
        employee.PermitType = request.PermitType;
        employee.PermitExpiryDate = request.PermitExpiryDate;
        employee.Subsidiary = request.Subsidiary;
        employee.Qualifications = request.Qualifications?.Trim();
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