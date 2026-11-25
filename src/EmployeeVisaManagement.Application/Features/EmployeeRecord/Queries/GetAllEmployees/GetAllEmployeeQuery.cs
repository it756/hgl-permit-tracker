using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared.Responses;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetAllEmployees;

public record GetAllEmployeesQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null
) : IRequest<Result<PaginatedResponse<EmployeeDto>>>;