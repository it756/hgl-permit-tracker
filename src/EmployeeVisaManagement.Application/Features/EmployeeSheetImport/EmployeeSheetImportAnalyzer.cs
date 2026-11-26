using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport;

internal static class EmployeeSheetImportAnalyzer
{
    public static async Task<EmployeeSheetImportPreviewDto> AnalyzeAsync(
        IReadOnlyList<GoogleSheetRow> rows,
        IEmployeeRepository employeeRepository,
        CancellationToken cancellationToken)
    {
        var parsedRows = ParseRows(rows);
        var employees = await employeeRepository.GetAllAsync(cancellationToken);
        var preview = new EmployeeSheetImportPreviewDto
        {
            SnapshotHash = Hash(rows),
            DataRowCount = parsedRows.Rows.Count
        };

        var duplicateRows = parsedRows.Rows
            .Values
            .GroupBy(row => row.EmployeeId is null ? row.IdentityKey : $"ID|{row.EmployeeId}", StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group.Skip(1).Select(row => row.RowNumber))
            .ToHashSet();

        foreach (var parsed in parsedRows.Rows.Values)
        {
            var dto = new EmployeeSheetImportRowDto
            {
                RowNumber = parsed.RowNumber,
                EmployeeId = parsed.EmployeeId,
                FullName = parsed.FullName,
                Sex = parsed.Sex,
                PermitType = parsed.PermitType,
                PermitExpiryDate = parsed.PermitExpiryDate,
                Subsidiary = parsed.Subsidiary,
                Qualifications = parsed.Qualifications,
                RenewalDecision = parsed.RenewalDecision,
                Errors = [.. parsed.Errors]
            };

            if (duplicateRows.Contains(parsed.RowNumber))
            {
                dto.Status = EmployeeSheetRowStatus.DuplicateInSheet;
                dto.Errors.Add("This row duplicates an earlier row in the sheet.");
            }
            else if (parsed.Errors.Count > 0)
            {
                dto.Status = EmployeeSheetRowStatus.Invalid;
            }
            else if (parsed.EmployeeId is not null)
            {
                var existing = employees.FirstOrDefault(employee => employee.EmployeeId == parsed.EmployeeId);
                dto.Status = existing is null ? EmployeeSheetRowStatus.EmployeeIdNotFound : EmployeeSheetRowStatus.AlreadyImported;
                if (existing is null)
                    dto.Errors.Add("EmployeeID does not match an employee in this system.");
            }
            else
            {
                var candidates = employees.Where(employee =>
                    EmployeeSheetRowMapper.NormalizeIdentityName(employee.FullName) ==
                    EmployeeSheetRowMapper.NormalizeIdentityName(parsed.FullName) &&
                    employee.PermitType == parsed.PermitType).ToList();
                if (candidates.Count == 1)
                {
                    dto.Status = EmployeeSheetRowStatus.PossibleExistingEmployee;
                    dto.CandidateEmployeeId = candidates[0].EmployeeId;
                }
                else if (candidates.Count > 1)
                {
                    dto.Status = EmployeeSheetRowStatus.AmbiguousMatch;
                    dto.Errors.Add("Multiple employees match this name and permit type.");
                }
                else
                {
                    dto.Status = EmployeeSheetRowStatus.ReadyToCreate;
                }
            }

            switch (dto.Status)
            {
                case EmployeeSheetRowStatus.ReadyToCreate: preview.ReadyToCreateCount++; break;
                case EmployeeSheetRowStatus.PossibleExistingEmployee: preview.PossibleExistingEmployeeCount++; break;
                case EmployeeSheetRowStatus.AlreadyImported: preview.AlreadyImportedCount++; break;
                case EmployeeSheetRowStatus.Invalid:
                case EmployeeSheetRowStatus.AmbiguousMatch:
                case EmployeeSheetRowStatus.EmployeeIdNotFound: preview.InvalidCount++; break;
                case EmployeeSheetRowStatus.DuplicateInSheet: preview.DuplicateCount++; break;
            }
            preview.Rows.Add(dto);
        }
        return preview;
    }

    public static (HeaderColumns Header, Dictionary<int, ParsedEmployeeSheetRow> Rows) ParseRows(
        IReadOnlyList<GoogleSheetRow> rows)
    {
        if (rows.Count == 0)
            throw new InvalidOperationException("The configured sheet is empty. Add the required header row first.");
        var headerRow = rows.FirstOrDefault(row => row.RowNumber == 1) ?? rows[0];
        var header = EmployeeSheetRowMapper.ReadHeaders(headerRow.Values, out var errors);
        if (header is null)
            throw new InvalidOperationException(string.Join(" ", errors));
        var parsed = rows.Where(row => row.RowNumber > headerRow.RowNumber && !EmployeeSheetRowMapper.IsBlankRow(row.Values))
            .ToDictionary(row => row.RowNumber, row => EmployeeSheetRowMapper.Parse(row.RowNumber, row.Values, header));
        return (header, parsed);
    }

    private static string Hash(IReadOnlyList<GoogleSheetRow> rows)
    {
        var normalized = rows.OrderBy(row => row.RowNumber)
            .Select(row => new { row.RowNumber, row.Values });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(normalized))));
    }
}
