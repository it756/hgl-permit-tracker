using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync;

public enum EmployeeSheetSyncRowStatus
{
    Modified,
    Unchanged,
    Unmatched,
    DuplicateInSheet,
    Invalid
}

public sealed class EmployeeSheetSyncPreviewDto
{
    public string SnapshotHash { get; set; } = string.Empty;
    public int DataRowCount { get; set; }
    public int ModifiedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int UnmatchedCount { get; set; }
    public int DuplicateCount { get; set; }
    public int InvalidCount { get; set; }
    public int CreatedProposalCount { get; set; }
    public int FlaggedForReviewCount { get; set; }
    public List<EmployeeSheetSyncRowDto> Rows { get; set; } = [];
    public List<MissingSheetEmployeeDto> MissingEmployees { get; set; } = [];
}

public sealed class EmployeeSheetSyncRowDto
{
    public int RowNumber { get; set; }
    public EmployeeSheetSyncRowStatus Status { get; set; }
    public string? EmployeeId { get; set; }
    public string? FullName { get; set; }
    public List<EmployeeSheetFieldChangeDto> Changes { get; set; } = [];
    public List<string> Errors { get; set; } = [];
}

public sealed class EmployeeSheetFieldChangeDto
{
    public string Field { get; set; } = string.Empty;
    public string? DatabaseValue { get; set; }
    public string? SheetValue { get; set; }
}

public sealed class MissingSheetEmployeeDto
{
    public string EmployeeId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
}

public sealed class EmployeeSheetProposalDto
{
    public Guid Id { get; set; }
    public EmployeeSheetProposalType Type { get; set; }
    public EmployeeSheetProposalStatus Status { get; set; }
    public string? EmployeeId { get; set; }
    public Guid? EmployeeRecordId { get; set; }
    public int? SheetRowNumber { get; set; }
    public string? DatabaseValuesJson { get; set; }
    public string? ProposedValuesJson { get; set; }
    public string? LatestDatabaseValuesJson { get; set; }
    public string? LatestProposedValuesJson { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
    public DateTimeOffset LastDetectedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
}

public sealed class EmployeeSheetProposalBulkReviewDto
{
    public int SucceededCount { get; set; }
    public int FailedCount { get; set; }
    public List<EmployeeSheetProposalBulkReviewRowDto> Rows { get; set; } = [];
}

public sealed class EmployeeSheetProposalBulkReviewRowDto
{
    public Guid ProposalId { get; set; }
    public bool IsSuccess { get; set; }
    public EmployeeSheetProposalStatus? Status { get; set; }
    public List<string> Errors { get; set; } = [];
}

public sealed class EmployeeSheetSyncRunDto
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
