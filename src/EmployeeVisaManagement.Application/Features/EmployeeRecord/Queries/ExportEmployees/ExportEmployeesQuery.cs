using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.ExportEmployees;

public sealed record ExportEmployeesQuery : IRequest<Result<List<EmployeeDto>>>;
