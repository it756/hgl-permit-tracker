using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetSingleEmployee;

public class GetEmployeeByIdQueryHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetSingleEmployeeQuery, Result<EmployeeDto>>
{
    public async Task<Result<EmployeeDto>> Handle(
        GetSingleEmployeeQuery request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (employee is null)
            return Result<EmployeeDto>.Fail("Employee Not Found");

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