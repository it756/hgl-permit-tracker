using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;
using System.Text.Json;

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

        var employeeIdNumber = await employeeRepository.GetNextEmployeeIdNumberAsync(
            cancellationToken);

        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeId = $"HGL{employeeIdNumber}",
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

        await employeeRepository.AddWithAuditAsync(
            employee,
            new EmployeeVisaManagement.Domain.Entities.AuditLog
        {
            Id = Guid.NewGuid(),
            EntityType = "Employee",
            EntityId = employee.EmployeeId,
            Action = "Created",
            PerformedByUserId = request.CreatedByUserId,
            PerformedAt = employee.CreatedAt,
            Changes = JsonSerializer.Serialize(new
            {
                before = (object?)null,
                after = new
                {
                    employee.EmployeeId,
                    employee.FullName,
                    employee.Sex,
                    employee.PermitType,
                    employee.PermitExpiryDate,
                    employee.Subsidiary,
                    employee.Qualifications,
                    employee.RenewalDecision
                }
            })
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
            RenewalDecision = employee.RenewalDecision,
            Qualifications = employee.Qualifications,
            CreatedByUserId = employee.CreatedByUserId,
            CreatedAt = employee.CreatedAt,
            UpdatedAt = employee.UpdatedAt,
            UpdatedByUserId = employee.UpdatedByUserId
        });
    }
}
