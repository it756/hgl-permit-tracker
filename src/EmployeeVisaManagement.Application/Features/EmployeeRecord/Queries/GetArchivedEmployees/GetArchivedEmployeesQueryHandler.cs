using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using EmployeeVisaManagement.Shared.Responses;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetArchivedEmployees;

public sealed class GetArchivedEmployeesQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<GetArchivedEmployeesQuery, Result<PaginatedResponse<ArchivedEmployeeDto>>>
{
    public async Task<Result<PaginatedResponse<ArchivedEmployeeDto>>> Handle(
        GetArchivedEmployeesQuery request,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        if (request.PageNumber < 1)
            errors.Add("Page Number must be greater than zero.");
        if (request.PageSize is < 1 or > 100)
            errors.Add("Page Size must be between 1 and 100.");

        if (errors.Count > 0)
            return Result<PaginatedResponse<ArchivedEmployeeDto>>.Fail(errors);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (employees, totalCount) = await employeeRepository.GetArchivedPagedAsync(
            request.PageNumber,
            request.PageSize,
            request.SearchTerm,
            today,
            cancellationToken);

        return Result<PaginatedResponse<ArchivedEmployeeDto>>.Success(new PaginatedResponse<ArchivedEmployeeDto>
        {
            Data = employees,
            Page = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = totalCount
        });
    }
}
