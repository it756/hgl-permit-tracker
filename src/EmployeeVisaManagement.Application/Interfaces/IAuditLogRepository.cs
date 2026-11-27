namespace EmployeeVisaManagement.Application.Interfaces;

public sealed record AuditLogListItem(
    Guid Id,
    string EntityType,
    string EntityId,
    string Action,
    string PerformedByUserId,
    string PerformedByName,
    DateTimeOffset PerformedAt,
    string? Changes);

public interface IAuditLogRepository
{
    Task<(List<AuditLogListItem> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? employeeId, CancellationToken cancellationToken);
}
