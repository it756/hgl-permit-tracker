using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync;

public sealed class PreviewEmployeeSheetSyncHandler(
    IGoogleSheetsGateway sheets,
    IEmployeeRepository employeeRepository,
    IEmployeeSheetSyncCheckLock checkLock)
    : IRequestHandler<PreviewEmployeeSheetSyncQuery, Result<EmployeeSheetSyncPreviewDto>>
{
    public async Task<Result<EmployeeSheetSyncPreviewDto>> Handle(
        PreviewEmployeeSheetSyncQuery request,
        CancellationToken cancellationToken)
    {
        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var comparison = await CompareAsync(cancellationToken);
        return Result<EmployeeSheetSyncPreviewDto>.Success(comparison.Preview);
    }

    internal async Task<EmployeeSheetSyncComparison> CompareAsync(
        CancellationToken cancellationToken)
    {
        var sheetRows = await sheets.ReadRowsAsync(cancellationToken);
        var importPreview = await EmployeeSheetImportAnalyzer.AnalyzeAsync(
            sheetRows, employeeRepository, cancellationToken);
        var parsedSheet = EmployeeSheetImportAnalyzer.ParseRows(sheetRows);
        var employees = await employeeRepository.GetAllAsync(cancellationToken);
        var byEmployeeId = employees.ToDictionary(employee => employee.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var duplicateEmployeeIds = parsedSheet.Rows.Values
            .GroupBy(row => string.IsNullOrWhiteSpace(row.EmployeeId)
                ? $"ROW|{EmployeeSheetRowMapper.NormalizeIdentityName(row.FullName)}|{row.PermitType}"
                : $"ID|{row.EmployeeId}", StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group.Select(row => row.RowNumber))
            .ToHashSet();
        var sheetEmployeeIds = parsedSheet.Rows.Values
            .Where(row => !string.IsNullOrWhiteSpace(row.EmployeeId))
            .Select(row => row.EmployeeId!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var preview = new EmployeeSheetSyncPreviewDto
        {
            SnapshotHash = importPreview.SnapshotHash,
            DataRowCount = parsedSheet.Rows.Count
        };

        foreach (var parsed in parsedSheet.Rows.Values.OrderBy(row => row.RowNumber))
        {
            var result = new EmployeeSheetSyncRowDto
            {
                RowNumber = parsed.RowNumber,
                EmployeeId = parsed.EmployeeId,
                FullName = parsed.FullName,
                Errors = [.. parsed.Errors]
            };

            if (duplicateEmployeeIds.Contains(parsed.RowNumber))
            {
                result.Status = EmployeeSheetSyncRowStatus.DuplicateInSheet;
                result.Errors.Add("EmployeeID appears in more than one sheet row.");
                preview.DuplicateCount++;
            }
            else if (parsed.Errors.Count > 0)
            {
                result.Status = EmployeeSheetSyncRowStatus.Invalid;
                preview.InvalidCount++;
            }
            else if (string.IsNullOrWhiteSpace(parsed.EmployeeId))
            {
                result.Status = EmployeeSheetSyncRowStatus.Unmatched;
                result.Errors.Add("EmployeeID is blank. This row is not matched by name; review it manually.");
                preview.UnmatchedCount++;
            }
            else if (!byEmployeeId.TryGetValue(parsed.EmployeeId, out var employee))
            {
                result.Status = EmployeeSheetSyncRowStatus.Unmatched;
                result.Errors.Add("EmployeeID does not match an employee in the database.");
                preview.UnmatchedCount++;
            }
            else
            {
                result.Changes = Compare(employee, parsed);
                if (result.Changes.Count == 0)
                {
                    result.Status = EmployeeSheetSyncRowStatus.Unchanged;
                    preview.UnchangedCount++;
                }
                else
                {
                    result.Status = EmployeeSheetSyncRowStatus.Modified;
                    preview.ModifiedCount++;
                }
            }

            preview.Rows.Add(result);
        }

        preview.MissingEmployees = employees
            .Where(employee => !sheetEmployeeIds.Contains(employee.EmployeeId))
            .OrderBy(employee => employee.EmployeeId, StringComparer.Ordinal)
            .Select(employee => new MissingSheetEmployeeDto
            {
                EmployeeId = employee.EmployeeId,
                FullName = employee.FullName
            })
            .ToList();

        return new EmployeeSheetSyncComparison(preview, parsedSheet, employees);
    }

    private static List<EmployeeSheetFieldChangeDto> Compare(
        Employee employee,
        ParsedEmployeeSheetRow row)
    {
        var changes = new List<EmployeeSheetFieldChangeDto>();
        AddStringChange(changes, "FullName", employee.FullName, row.FullName, normalizeWhitespace: true);
        AddChange(changes, "Sex", employee.Sex.ToString(), row.Sex?.ToString());
        AddChange(changes, "PermitType", employee.PermitType.ToString(), row.PermitType?.ToString());
        AddChange(changes, "PermitExpiryDate", DateValue(employee.PermitExpiryDate), DateValue(row.PermitExpiryDate));
        AddChange(changes, "Subsidiary", employee.Subsidiary.ToString(), row.Subsidiary?.ToString());
        AddStringChange(changes, "Qualifications", employee.Qualifications, row.Qualifications);
        AddChange(
            changes,
            "RenewalDecision",
            (employee.RenewalDecision ?? RenewalDecision.Pending).ToString(),
            (row.RenewalDecision ?? RenewalDecision.Pending).ToString());
        return changes;
    }

    private static void AddStringChange(
        List<EmployeeSheetFieldChangeDto> changes,
        string field,
        string? databaseValue,
        string? sheetValue,
        bool normalizeWhitespace = false)
    {
        var left = normalizeWhitespace
            ? NormalizeWhitespace(databaseValue)
            : (databaseValue ?? string.Empty).Trim();
        var right = normalizeWhitespace
            ? NormalizeWhitespace(sheetValue)
            : (sheetValue ?? string.Empty).Trim();
        if (!string.Equals(left, right, StringComparison.OrdinalIgnoreCase))
            changes.Add(new EmployeeSheetFieldChangeDto
            {
                Field = field,
                DatabaseValue = databaseValue,
                SheetValue = sheetValue
            });
    }

    private static void AddChange(
        List<EmployeeSheetFieldChangeDto> changes,
        string field,
        string? databaseValue,
        string? sheetValue)
    {
        if (!string.Equals(databaseValue, sheetValue, StringComparison.Ordinal))
            changes.Add(new EmployeeSheetFieldChangeDto
            {
                Field = field,
                DatabaseValue = databaseValue,
                SheetValue = sheetValue
            });
    }

    private static string? DateValue(DateOnly? value) => value?.ToString("yyyy-MM-dd");

    private static string NormalizeWhitespace(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

internal sealed record EmployeeSheetSyncComparison(
    EmployeeSheetSyncPreviewDto Preview,
    (HeaderColumns Header, Dictionary<int, ParsedEmployeeSheetRow> Rows) ParsedSheet,
    List<Employee> Employees);
