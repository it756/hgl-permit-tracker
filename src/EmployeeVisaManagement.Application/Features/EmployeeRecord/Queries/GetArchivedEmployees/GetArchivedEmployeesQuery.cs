using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using EmployeeVisaManagement.Shared.Responses;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetArchivedEmployees;

public sealed record GetArchivedEmployeesQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null
) : IRequest<Result<PaginatedResponse<ArchivedEmployeeDto>>>;
