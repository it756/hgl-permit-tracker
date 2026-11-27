using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Roles = "Admin HR")]
public sealed class AuditLogsController(IAuditLogRepository auditLogs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest(ApiResponse<object>.Failure("Page must be positive and pageSize must be between 1 and 100.", null));

        var (items, count) = await auditLogs.GetPagedAsync(page, pageSize, employeeId, cancellationToken);
        var result = new PaginatedResponse<AuditLogListItem>
        {
            Data = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = count
        };
        return Ok(ApiResponse<PaginatedResponse<AuditLogListItem>>.Success(result, "Audit history retrieved."));
    }
}
