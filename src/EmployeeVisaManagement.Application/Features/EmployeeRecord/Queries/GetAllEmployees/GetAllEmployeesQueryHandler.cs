using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetAllEmployees;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared.Responses;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetAllEmployees;

public class GetAllEmployeesQueryHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetAllEmployeesQuery, Result<PaginatedResponse<EmployeeDto>>>
{
    public async Task<Result<PaginatedResponse<EmployeeDto>>> Handle(
        GetAllEmployeesQuery request,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        if (request.PageNumber < 1)
            errors.Add("Page Number must be greater than zero.");

        if (request.PageSize < 1 || request.PageSize > 100)
            errors.Add("Page Size must be between 1 and 100.");

        if (request.PermitStatus.HasValue &&
            !Enum.IsDefined(typeof(PermitStatus), request.PermitStatus.Value))
            errors.Add("Permit Status is invalid.");

        if (errors.Count > 0)
            return Result<PaginatedResponse<EmployeeDto>>.Fail(errors);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (employees, totalCount) =
            await employeeRepository.GetPagedAsync(
                request.PageNumber,
                request.PageSize,
                request.SearchTerm,
                request.PermitStatus,
                request.ExpiryRange,
                today,
                cancellationToken);

        var employeeDtos = employees.Select(employee => new EmployeeDto
        {
            Id = employee.Id,
            EmployeeId = employee.EmployeeId,
            FullName = employee.FullName,
            Sex = employee.Sex,
            PermitType = employee.PermitType,
            PermitExpiryDate = employee.PermitExpiryDate,
            PermitStatus = PermitStatusResolver.Resolve(employee.PermitExpiryDate, today),
            Subsidiary = employee.Subsidiary,
            Qualifications = employee.Qualifications,
            RenewalDecision = employee.RenewalDecision,
            CreatedByUserId = employee.CreatedByUserId,
            CreatedAt = employee.CreatedAt,
            UpdatedAt = employee.UpdatedAt,
            UpdatedByUserId = employee.UpdatedByUserId
        }).ToList();

         var response = new PaginatedResponse<EmployeeDto>
        {
            Data = employeeDtos,
            Page = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<EmployeeDto>>.Success(response);
    }
}
