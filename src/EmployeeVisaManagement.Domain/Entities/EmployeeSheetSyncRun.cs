using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Domain.Entities;

public sealed class EmployeeSheetSyncRun
{
    public Guid Id { get; set; }
    public EmployeeSheetSyncTrigger Trigger { get; set; }
    public EmployeeSheetSyncRunStatus Status { get; set; }
    public string? TriggeredByUserId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? SnapshotHash { get; set; }
    public int DataRowCount { get; set; }
    public int ModifiedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int MissingCount { get; set; }
    public int InvalidCount { get; set; }
    public int DuplicateCount { get; set; }
    public int CreatedProposalCount { get; set; }
    public int FlaggedProposalCount { get; set; }
    public string? FailureMessage { get; set; }
}
