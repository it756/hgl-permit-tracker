using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;
using System.Text.Json;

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

        var previousDecision = employee.RenewalDecision;
        employee.RenewalDecision = request.RenewalDecision;
        employee.UpdatedByUserId = request.UpdatedByUserId;
        employee.UpdatedAt = DateTimeOffset.UtcNow;

        await employeeRepository.UpdateWithAuditAsync(
            employee,
            new EmployeeVisaManagement.Domain.Entities.AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = "Employee",
                EntityId = employee.EmployeeId,
                Action = "RenewalDecisionUpdated",
                PerformedByUserId = request.UpdatedByUserId,
                PerformedAt = employee.UpdatedAt!.Value,
                Changes = JsonSerializer.Serialize(new
                {
                    before = new { renewalDecision = previousDecision },
                    after = new { renewalDecision = employee.RenewalDecision }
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
            Qualifications = employee.Qualifications,
            RenewalDecision = employee.RenewalDecision,
            CreatedByUserId = employee.CreatedByUserId,
            CreatedAt = employee.CreatedAt,
            UpdatedAt = employee.UpdatedAt,
            UpdatedByUserId = employee.UpdatedByUserId
        });

    }
}
