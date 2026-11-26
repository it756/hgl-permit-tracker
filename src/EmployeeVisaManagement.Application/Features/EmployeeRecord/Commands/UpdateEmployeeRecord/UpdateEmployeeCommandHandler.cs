using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateEmployeeRecord;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;
using System.Text.Json;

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

        var before = new
        {
            employee.FullName,
            employee.Sex,
            employee.PermitType,
            employee.PermitExpiryDate,
            employee.Subsidiary,
            employee.Qualifications,
            employee.RenewalDecision
        };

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

        var after = new
        {
            employee.FullName,
            employee.Sex,
            employee.PermitType,
            employee.PermitExpiryDate,
            employee.Subsidiary,
            employee.Qualifications,
            employee.RenewalDecision
        };

        await employeeRepository.UpdateWithAuditAsync(
            employee,
            new EmployeeVisaManagement.Domain.Entities.AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = "Employee",
                EntityId = employee.EmployeeId,
                Action = "Updated",
                PerformedByUserId = request.UpdatedByUserId,
                PerformedAt = employee.UpdatedAt!.Value,
                Changes = JsonSerializer.Serialize(new { before, after })
            },
            cancellationToken);

        return Result<EmployeeDto>.Success(new EmployeeDto
        {
            Id = employee.Id,
            EmployeeId = employee.EmployeeId,
            FullName = employee.FullName,
            Sex = employee.Sex,
            PermitType = employee.PermitType,
            PermitExpiryDate = employee.PermitExpiryDate,
            PermitStatus = PermitStatusResolver.Resolve(employee.PermitExpiryDate, DateOnly.FromDateTime(DateTime.UtcNow)),
            Subsidiary = employee.Subsidiary,
            Qualifications = employee.Qualifications,
            RenewalDecision = employee.RenewalDecision,
            CreatedByUserId = employee.CreatedByUserId,
            CreatedAt = employee.CreatedAt,
            UpdatedAt = employee.UpdatedAt,
            UpdatedByUserId = employee.UpdatedByUserId
        });
    }
}
