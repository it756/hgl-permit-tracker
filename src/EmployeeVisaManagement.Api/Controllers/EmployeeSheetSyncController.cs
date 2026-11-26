using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.CheckEmployeeSheetSync;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ResolveEmployeeSheetProposal;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposal;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.ReviewEmployeeSheetProposals;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetProposals;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetSyncHistory;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared.Responses;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeVisaManagement.Api.Controllers;

[ApiController]
[Route("api/v1/employee-sheet-sync")]
[Authorize(Roles = "Admin HR,HR")]
public sealed class EmployeeSheetSyncController(IMediator mediator) : ControllerBase
{
    [HttpGet("preview")]
    public async Task<IActionResult> Preview(CancellationToken cancellationToken)
    {
        try
        {
            var result = await mediator.Send(new PreviewEmployeeSheetSyncQuery(), cancellationToken);
            return result.IsSuccess
                ? Ok(ApiResponse<EmployeeSheetSyncPreviewDto>.Success(result.Value!, "Sheet sync comparison preview created."))
                : BadRequest(ApiResponse<EmployeeSheetSyncPreviewDto>.Failure("Could not compare the sheet.", result.Errors));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetSyncPreviewDto>.Failure("Could not compare the sheet.", [exception.Message]));
        }
    }

    [HttpPost("check-now")]
    public async Task<IActionResult> CheckNow(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<EmployeeSheetSyncPreviewDto>.Failure("User not authenticated.", null));

        try
        {
            var result = await mediator.Send(new CheckEmployeeSheetSyncCommand(
                EmployeeSheetSyncTrigger.Manual, userId), cancellationToken);
            return result.IsSuccess
                ? Ok(ApiResponse<EmployeeSheetSyncPreviewDto>.Success(result.Value!, "Google Sheets check completed."))
                : BadRequest(ApiResponse<EmployeeSheetSyncPreviewDto>.Failure("Could not check the sheet.", result.Errors));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetSyncPreviewDto>.Failure("Could not check the sheet.", [exception.Message]));
        }
    }

    [HttpGet("proposals")]
    public async Task<IActionResult> GetProposals(
        [FromQuery] EmployeeSheetProposalStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetEmployeeSheetProposalsQuery(status), cancellationToken);
        return result.IsSuccess
            ? Ok(ApiResponse<List<EmployeeSheetProposalDto>>.Success(result.Value!, "Sheet change proposals retrieved."))
            : BadRequest(ApiResponse<List<EmployeeSheetProposalDto>>.Failure("Could not retrieve sheet change proposals.", result.Errors));
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory(
        [FromQuery] int count = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetEmployeeSheetSyncHistoryQuery(count), cancellationToken);
        return result.IsSuccess
            ? Ok(ApiResponse<List<EmployeeSheetSyncRunDto>>.Success(result.Value!, "Sheet sync history retrieved."))
            : BadRequest(ApiResponse<List<EmployeeSheetSyncRunDto>>.Failure("Could not retrieve sheet sync history.", result.Errors));
    }

    [HttpPost("proposals/{id:guid}/approve")]
    [Authorize(Roles = "Admin HR")]
    public Task<IActionResult> ApproveProposal(
        Guid id,
        [FromBody] ReviewEmployeeSheetProposalRequest? request,
        CancellationToken cancellationToken) =>
        ReviewProposal(id, approve: true, request, cancellationToken);

    [HttpPost("proposals/{id:guid}/reject")]
    [Authorize(Roles = "Admin HR")]
    public Task<IActionResult> RejectProposal(
        Guid id,
        [FromBody] ReviewEmployeeSheetProposalRequest? request,
        CancellationToken cancellationToken) =>
        ReviewProposal(id, approve: false, request, cancellationToken);

    [HttpPost("proposals/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveUnmatchedProposal(
        Guid id,
        [FromBody] ResolveEmployeeSheetProposalRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<EmployeeSheetProposalDto>.Failure("User not authenticated.", null));

        try
        {
            var result = await mediator.Send(new ResolveEmployeeSheetProposalCommand(
                id, request.EmployeeId, userId), cancellationToken);
            if (!result.IsSuccess)
                return Conflict(ApiResponse<EmployeeSheetProposalDto>.Failure("Unmatched employee could not be resolved.", result.Errors));
            return Ok(ApiResponse<EmployeeSheetProposalDto>.Success(result.Value!, "Employee identity linked to the sheet row."));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetProposalDto>.Failure("Unmatched employee could not be resolved.", [exception.Message]));
        }
    }

    [HttpPost("proposals/bulk-review")]
    [Authorize(Roles = "Admin HR")]
    public async Task<IActionResult> ReviewProposalsInBulk(
        [FromBody] BulkReviewEmployeeSheetProposalsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<EmployeeSheetProposalBulkReviewDto>.Failure("User not authenticated.", null));

        var result = await mediator.Send(new ReviewEmployeeSheetProposalsCommand(
            request.ProposalIds,
            request.Approve,
            request.ReviewNote,
            userId), cancellationToken);
        return result.IsSuccess
            ? Ok(ApiResponse<EmployeeSheetProposalBulkReviewDto>.Success(result.Value!, "Bulk proposal review completed."))
            : BadRequest(ApiResponse<EmployeeSheetProposalBulkReviewDto>.Failure("Bulk proposal review failed.", result.Errors));
    }

    private async Task<IActionResult> ReviewProposal(
        Guid id,
        bool approve,
        ReviewEmployeeSheetProposalRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized(ApiResponse<EmployeeSheetProposalDto>.Failure("User not authenticated.", null));

        try
        {
            var result = await mediator.Send(new ReviewEmployeeSheetProposalCommand(
                id, approve, request?.ReviewNote, userId), cancellationToken);
            if (!result.IsSuccess)
                return Conflict(ApiResponse<EmployeeSheetProposalDto>.Failure("Proposal review could not be completed.", result.Errors));
            return Ok(ApiResponse<EmployeeSheetProposalDto>.Success(
                result.Value!, approve ? "Proposal approved." : "Proposal rejected."));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(ApiResponse<EmployeeSheetProposalDto>.Failure("Proposal review could not be completed.", [exception.Message]));
        }
    }
}

public sealed class ReviewEmployeeSheetProposalRequest
{
    public string? ReviewNote { get; set; }
}

public sealed class BulkReviewEmployeeSheetProposalsRequest
{
    public List<Guid> ProposalIds { get; set; } = [];
    public bool Approve { get; set; }
    public string? ReviewNote { get; set; }
}

public sealed class ResolveEmployeeSheetProposalRequest
{
    public string EmployeeId { get; set; } = string.Empty;
}
