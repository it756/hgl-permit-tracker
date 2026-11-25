using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
public class CreateEmployeeCommandHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<CreateEmployeeCommand, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(
        CreateEmployeeCommand request,
        CancellationToken cancellationToken)
    {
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

        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Sex = request.Sex,
            PermitType = request.PermitType,
            PermitExpiryDate = request.PermitExpiryDate,
            Subsidiary = request.Subsidiary,
            Qualifications = request.Qualifications?.Trim() ?? string.Empty,
            RenewalDecision = request.RenewalDecision
                ?? RenewalDecision.Pending,
            CreatedByUserId = request.CreatedByUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await employeeRepository.AddAsync(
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
            RenewalDecision = employee.RenewalDecision,
            Qualifications = employee.Qualifications,
            CreatedAt = employee.CreatedAt
        });
    }
}