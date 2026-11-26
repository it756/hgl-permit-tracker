using System.Security.Claims;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Commands.ApplyEmployeeSheetImport;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Queries.PreviewEmployeeSheetImport;
using EmployeeVisaManagement.Shared.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/employee-sheet-import")]
[Authorize(Roles = "Admin HR,HR")]
public sealed class EmployeeSheetImportController(IMediator mediator) : ControllerBase
{
    [HttpGet("preview")]
    public async Task<IActionResult> Preview(CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.Send(new PreviewEmployeeSheetImportQuery(), cancellationToken);
            return result.IsSuccess
                ? Ok(ApiResponse<EmployeeSheetImportPreviewDto>.Success(result.Value!, "Sheet import preview created."))
                : BadRequest(ApiResponse<EmployeeSheetImportPreviewDto>.Failure("Could not preview the sheet.", result.Errors));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetImportPreviewDto>.Failure("Could not preview the sheet.", [exception.Message]));
        }
    }

    [HttpPost("apply")]
    public async Task<IActionResult> Apply(
        [FromBody] ApplyEmployeeSheetImportRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<EmployeeSheetImportApplyResultDto>.Failure("User not authenticated.", null));

        try
        {
            var result = await mediator.Send(new ApplyEmployeeSheetImportCommand(
                request.SnapshotHash,
                request.RowNumbers,
                request.ApplyAllRows,
                userId), cancellationToken);
            if (!result.IsSuccess)
                return Conflict(ApiResponse<EmployeeSheetImportApplyResultDto>.Failure("Could not apply the sheet import.", result.Errors));
            return Ok(ApiResponse<EmployeeSheetImportApplyResultDto>.Success(result.Value!, "Sheet import completed."));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetImportApplyResultDto>.Failure("Could not apply the sheet import.", [exception.Message]));
        }
    }
}
