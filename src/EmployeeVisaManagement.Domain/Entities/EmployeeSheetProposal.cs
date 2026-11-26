using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Domain.Entities;

public sealed class EmployeeSheetProposal
{
    public Guid Id { get; set; }
    public EmployeeSheetProposalType Type { get; set; }
    public EmployeeSheetProposalStatus Status { get; set; }
    public string ProposalKey { get; set; } = string.Empty;
    public string? EmployeeId { get; set; }
    public Guid? EmployeeRecordId { get; set; }
    public int? SheetRowNumber { get; set; }
    public string? DatabaseValuesJson { get; set; }
    public string? ProposedValuesJson { get; set; }
    public string? LatestDatabaseValuesJson { get; set; }
    public string? LatestProposedValuesJson { get; set; }
    public string? DatabaseFingerprint { get; set; }
    public string? ProposedFingerprint { get; set; }
    public string? LatestDatabaseFingerprint { get; set; }
    public string? LatestProposedFingerprint { get; set; }
    public string SnapshotHash { get; set; } = string.Empty;
    public string? LatestSnapshotHash { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
    public DateTimeOffset LastDetectedAt { get; set; }
    public string? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
}
