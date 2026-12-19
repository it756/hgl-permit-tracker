
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.ArchiveEmployee;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UnarchiveEmployee;
using EmployeeVisaManagement.Application.Exceptions;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateEmployeeRecord;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UpdateRenewalDecision;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetSingleEmployee;
using static EmployeeVisaManagement.Shared.Responses.ApiResponse<EmployeeVisaManagement.Application.DTOs.EmployeeDto>;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetAllEmployees;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetArchivedEmployees;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetEmployeeDashboardSummary;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.ExportEmployees;
using System.Security.Claims;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize(Roles = "Admin HR,HR")]
public class EmployeesController(
    IMediator mediator,
    IEmployeeExcelExporter excelExporter) : ControllerBase
{
    [HttpGet("export")]
    public async Task<IActionResult> ExportEmployees(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ExportEmployeesQuery(), cancellationToken);
        if (!result.IsSuccess)
            return BadRequest(ApiResponse<object>.Failure("Employee export failed.", result.Errors));

        var file = excelExporter.CreateWorkbook(result.Value!);
        var filename = $"Employees_{DateTime.UtcNow:yyyyMMdd}.xlsx";
        return File(
            file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            filename);
    }

    [HttpPost]
    public async Task<IActionResult> CreateEmployee(
        [FromBody] EmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId is null)
            return Unauthorized(ApiResponse<EmployeeDto>.Failure("User not authenticated", null));

        var command = new CreateEmployeeCommand(
            request.FullName,
            request.Sex,
            request.PermitType,
            request.PermitExpiryDate,
            request.Subsidiary,
            request.Qualifications,
            request.RenewalDecision,
            userId
        );

        var result = await mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Errors.Contains(EmployeeIdConflictException.UserMessage, StringComparer.Ordinal))
                return Conflict(ApiResponse<EmployeeDto>.Failure("Employee ID conflict", result.Errors));

            return BadRequest(ApiResponse<EmployeeDto>.Failure("Employee creation failed",result.Errors));
        }

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<EmployeeDto>.Success(
                result.Value!,
                "Employee created successfully"));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateEmployee(
        Guid id,
        [FromBody] EmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId is null)return Unauthorized(ApiResponse<EmployeeDto>.Failure("User not authenticated", null));

        var command = new UpdateEmployeeCommand(
            id,
            request.FullName,
            request.Sex,
            request.PermitType,
            request.PermitExpiryDate,
            request.Subsidiary,
            request.Qualifications,
            request.RenewalDecision,
            userId
        );

        var result = await mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Errors.Contains("Employee Not Found"))
            return NotFound(ApiResponse<EmployeeDto>.Failure("Employee Not Found",result.Errors));

            return BadRequest(
                ApiResponse<EmployeeDto>.Failure(
                    "Employee update failed",
                    result.Errors));
        }

        return Ok(
            ApiResponse<EmployeeDto>.Success(
                result.Value!,
                "Employee updated successfully"));
    }

    [HttpPatch("{id:guid}/renewal-decision")]
    public async Task<IActionResult> UpdateRenewalDecision(
        Guid id,
        [FromBody] UpdateRenewalDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId is null)
        return Unauthorized(ApiResponse<EmployeeDto>.Failure("User not authenticated", null));

        var command = new UpdateRenewalDecisionCommand(
            id,
            request.RenewalDecision,
            userId
        );

        var result = await mediator.Send(command, cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Errors.Contains("Employee Not Found"))
                return NotFound(ApiResponse<EmployeeDto>.Failure("Employee Not Found",result.Errors));

            return BadRequest(
                ApiResponse<EmployeeDto>.Failure(
                    "Renewal decision update failed",
                    result.Errors));
        }

        return Ok(
            ApiResponse<EmployeeDto>.Success(
                result.Value!,
                "Renewal decision updated successfully"));
    }

    [HttpGet]
    public async Task<IActionResult> GetAllEmployees(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        [FromQuery] PermitStatus? permitStatus = null,
        [FromQuery] PermitExpiryRange? expiryRange = null,
        CancellationToken cancellationToken = default)
    {
        var query = new GetAllEmployeesQuery(
            page,
            pageSize,
            searchTerm,
            permitStatus,
            expiryRange);

        var result = await mediator.Send(query, cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<PaginatedResponse<EmployeeDto>>.Failure("Unable to retrieve employees",result.Errors));

        return Ok(
            ApiResponse<PaginatedResponse<EmployeeDto>>.Success(
                result.Value!,
                "Employees retrieved successfully"));
    }

    /// <summary>Returns archived employees with optional name search and pagination.</summary>
    [HttpGet("archived")]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<ArchivedEmployeeDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<ArchivedEmployeeDto>>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetArchivedEmployees(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(
            new GetArchivedEmployeesQuery(page, pageSize, searchTerm),
            cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(ApiResponse<PaginatedResponse<ArchivedEmployeeDto>>.Failure(
                "Unable to retrieve archived employees",
                result.Errors));

        return Ok(ApiResponse<PaginatedResponse<ArchivedEmployeeDto>>.Success(
            result.Value!,
            "Archived employees retrieved successfully"));
    }

    /// <summary>Returns employee and permit counts for the dashboard.</summary>
    [HttpGet("dashboard-summary")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDashboardSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDashboardSummaryDto>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetDashboardSummary(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new GetEmployeeDashboardSummaryQuery(),
            cancellationToken);

        if (!result.IsSuccess)
            return BadRequest(
                ApiResponse<EmployeeDashboardSummaryDto>.Failure(
                    "Unable to retrieve employee summary",
                    result.Errors));

        return Ok(
            ApiResponse<EmployeeDashboardSummaryDto>.Success(
                result.Value!,
                "Employee summary retrieved successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetEmployeeById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetSingleEmployeeQuery(id);

        var result = await mediator.Send(query, cancellationToken);

        if (!result.IsSuccess)
            return NotFound(ApiResponse<EmployeeDto>.Failure("Employee Not Found",result.Errors));

        return Ok(
            ApiResponse<EmployeeDto>.Success(
                result.Value!,
                "Employee retrieved successfully"));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveEmployee(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<object>.Failure("User not authenticated", null));

        var result = await mediator.Send(
            new ArchiveEmployeeCommand(id, userId),
            cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Errors.Contains("Employee Not Found"))
                return NotFound(ApiResponse<object>.Failure("Employee Not Found", result.Errors));

            return BadRequest(
                ApiResponse<object>.Failure("Employee archive failed", result.Errors));
        }

        return NoContent();
    }

    /// <summary>Restores an archived employee to the active register.</summary>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UnarchiveEmployee(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<object>.Failure("User not authenticated", null));

        var result = await mediator.Send(
            new UnarchiveEmployeeCommand(id, userId),
            cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.Errors.Contains("Employee Not Found"))
                return NotFound(ApiResponse<object>.Failure("Employee Not Found", result.Errors));

            if (result.Errors.Contains("Employee is not archived."))
                return Conflict(ApiResponse<object>.Failure("Employee is not archived", result.Errors));

            return BadRequest(ApiResponse<object>.Failure("Employee unarchive failed", result.Errors));
        }

        return NoContent();
    }
}
