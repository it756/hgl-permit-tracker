using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.ExportEmployees;

public sealed class ExportEmployeesQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<ExportEmployeesQuery, Result<List<EmployeeDto>>>
{
    public async Task<Result<List<EmployeeDto>>> Handle(
        ExportEmployeesQuery request,
        CancellationToken cancellationToken)
    {
        var employees = await employeeRepository.GetAllAsync(cancellationToken);
        var result = employees
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.EmployeeId, StringComparer.Ordinal)
            .Select(employee => new EmployeeDto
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
            })
            .ToList();

        return Result<List<EmployeeDto>>.Success(result);
    }
}
