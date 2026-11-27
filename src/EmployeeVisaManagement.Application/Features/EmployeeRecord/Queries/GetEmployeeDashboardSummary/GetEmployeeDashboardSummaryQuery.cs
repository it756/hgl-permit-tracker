using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetEmployeeDashboardSummary;

public sealed record GetEmployeeDashboardSummaryQuery
    : IRequest<Result<EmployeeDashboardSummaryDto>>;
