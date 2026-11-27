using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetEmployeeDashboardSummary;

public sealed class GetEmployeeDashboardSummaryQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeDashboardSummaryQuery, Result<EmployeeDashboardSummaryDto>>
{
    public async Task<Result<EmployeeDashboardSummaryDto>> Handle(
        GetEmployeeDashboardSummaryQuery request,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var summary = await employeeRepository.GetDashboardSummaryAsync(today, cancellationToken);
        return Result<EmployeeDashboardSummaryDto>.Success(summary);
    }
}
