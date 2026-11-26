using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Commands.ApplyEmployeeSheetImport;

public sealed class ApplyEmployeeSheetImportHandler(
    IGoogleSheetsGateway sheets,
    IEmployeeRepository employees,
    IEmployeeSheetSyncCheckLock checkLock,
    ISender sender)
    : IRequestHandler<ApplyEmployeeSheetImportCommand, Result<EmployeeSheetImportApplyResultDto>>
{
    public async Task<Result<EmployeeSheetImportApplyResultDto>> Handle(
        ApplyEmployeeSheetImportCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CreatedByUserId))
            return Result<EmployeeSheetImportApplyResultDto>.Fail("The authenticated user could not be determined.");
        if (string.IsNullOrWhiteSpace(request.SnapshotHash))
            return Result<EmployeeSheetImportApplyResultDto>.Fail("A preview snapshot hash is required.");
        if (!request.ApplyAllRows && request.RowNumbers.Count == 0)
            return Result<EmployeeSheetImportApplyResultDto>.Fail("Select sheet rows or set ApplyAllRows to true.");
        if (!request.ApplyAllRows && request.RowNumbers.Distinct().Count() != request.RowNumbers.Count)
            return Result<EmployeeSheetImportApplyResultDto>.Fail("Select one or more distinct sheet row numbers.");

        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var rows = await sheets.ReadRowsAsync(cancellationToken);
        var preview = await EmployeeSheetImportAnalyzer.AnalyzeAsync(rows, employees, cancellationToken);
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(preview.SnapshotHash),
                Encoding.UTF8.GetBytes(request.SnapshotHash)))
            return Result<EmployeeSheetImportApplyResultDto>.Fail("The sheet has changed since preview. Refresh the preview and try again.");

        var result = new EmployeeSheetImportApplyResultDto();
        var writes = new List<GoogleSheetEmployeeIdWrite>();
        var byRow = preview.Rows.ToDictionary(row => row.RowNumber);
        var parsedByRow = EmployeeSheetImportAnalyzer.ParseRows(rows);
        var rowNumbers = request.ApplyAllRows
            ? preview.Rows.Select(row => row.RowNumber).ToList()
            : request.RowNumbers.ToList();
        foreach (var rowNumber in rowNumbers)
        {
            if (!byRow.TryGetValue(rowNumber, out var row))
            {
                result.FailedCount++;
                result.Rows.Add(new() { RowNumber = rowNumber, Status = "Failed", Message = "The row is not present in the current preview." });
                continue;
            }

            if (row.Status == EmployeeSheetRowStatus.PossibleExistingEmployee && !string.IsNullOrWhiteSpace(row.CandidateEmployeeId))
            {
                writes.Add(new(rowNumber, parsedByRow.Header.EmployeeId + 1, row.CandidateEmployeeId));
                result.LinkedExistingCount++;
                result.Rows.Add(new() { RowNumber = rowNumber, Status = "LinkedExisting", EmployeeId = row.CandidateEmployeeId });
                continue;
            }

            if (row.Status != EmployeeSheetRowStatus.ReadyToCreate)
            {
                result.FailedCount++;
                result.Rows.Add(new() { RowNumber = rowNumber, Status = "Failed", EmployeeId = row.EmployeeId, Message = $"Row status is {row.Status}; only ReadyToCreate and PossibleExistingEmployee rows can be applied." });
                continue;
            }

            var parsed = parsedByRow.Rows[rowNumber];
            var created = await sender.Send(new CreateEmployeeCommand(
                parsed.FullName,
                parsed.Sex!.Value,
                parsed.PermitType!.Value,
                parsed.PermitExpiryDate,
                parsed.Subsidiary!.Value,
                parsed.Qualifications,
                parsed.RenewalDecision,
                request.CreatedByUserId), cancellationToken);
            if (!created.IsSuccess || created.Value is null)
            {
                result.FailedCount++;
                result.Rows.Add(new() { RowNumber = rowNumber, Status = "Failed", Message = string.Join("; ", created.Errors) });
                continue;
            }

            writes.Add(new(rowNumber, parsedByRow.Header.EmployeeId + 1, created.Value.EmployeeId));
            result.CreatedCount++;
            result.Rows.Add(new() { RowNumber = rowNumber, Status = "Created", EmployeeId = created.Value.EmployeeId });
        }

        if (writes.Count > 0)
        {
            try
            {
                await sheets.WriteEmployeeIdsAsync(writes, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                result.FailedCount += writes.Count;
                result.CreatedCount -= result.Rows.Count(row => row.Status == "Created" && writes.Any(write => write.RowNumber == row.RowNumber));
                result.LinkedExistingCount -= result.Rows.Count(row => row.Status == "LinkedExisting" && writes.Any(write => write.RowNumber == row.RowNumber));
                foreach (var row in result.Rows.Where(row => writes.Any(write => write.RowNumber == row.RowNumber)))
                {
                    row.Status = "WriteBackFailed";
                    row.Message = $"The sheet could not be updated. The employee may already exist; refresh preview before retrying. {exception.Message}";
                }
            }
        }

        return Result<EmployeeSheetImportApplyResultDto>.Success(result);
    }
}
