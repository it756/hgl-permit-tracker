namespace EmployeeVisaManagement.Application.DTOs;

/// <summary>Aggregated permit counts used by the dashboard.</summary>
public sealed record EmployeeDashboardSummaryDto(
    int TotalEmployees,
    int ActivePermits,
    int ExpiringIn60Days,
    int ExpiringIn30Days,
    int ExpiringIn14Days,
    int ExpiredPermits);
