using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

internal static class EmployeeSheetProposalSnapshot
{
    public static string DatabaseValues(Employee employee) => JsonSerializer.Serialize(new
    {
        employee.EmployeeId,
        employee.FullName,
        employee.Sex,
        employee.PermitType,
        employee.PermitExpiryDate,
        employee.Subsidiary,
        employee.Qualifications,
        employee.RenewalDecision
    });

    public static string SheetValues(ParsedEmployeeSheetRow row) => JsonSerializer.Serialize(new
    {
        row.EmployeeId,
        row.FullName,
        row.Sex,
        row.PermitType,
        row.PermitExpiryDate,
        row.Subsidiary,
        row.Qualifications,
        RenewalDecision = row.RenewalDecision ?? RenewalDecision.Pending
    });

    public static string Fingerprint(string value) => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static EmployeeSheetProposalDto ToDto(EmployeeSheetProposal proposal) => new()
    {
        Id = proposal.Id,
        Type = proposal.Type,
        Status = proposal.Status,
        EmployeeId = proposal.EmployeeId,
        EmployeeRecordId = proposal.EmployeeRecordId,
        SheetRowNumber = proposal.SheetRowNumber,
        DatabaseValuesJson = proposal.DatabaseValuesJson,
        ProposedValuesJson = proposal.ProposedValuesJson,
        LatestDatabaseValuesJson = proposal.LatestDatabaseValuesJson,
        LatestProposedValuesJson = proposal.LatestProposedValuesJson,
        DetectedAt = proposal.DetectedAt,
        LastDetectedAt = proposal.LastDetectedAt,
        ReviewedAt = proposal.ReviewedAt,
        ReviewNote = proposal.ReviewNote
    };
}
