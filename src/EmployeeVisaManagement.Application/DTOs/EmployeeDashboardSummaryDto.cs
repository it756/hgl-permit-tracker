namespace EmployeeVisaManagement.Application.DTOs;

/// <summary>Aggregated permit counts used by the dashboard.</summary>
public sealed record EmployeeDashboardSummaryDto(
    int TotalEmployees,
    int ActivePermits,
    int ExpiringIn1To14Days,
    int ExpiringIn15To30Days,
    int ExpiringIn31To60Days,
    int ExpiredPermits);
