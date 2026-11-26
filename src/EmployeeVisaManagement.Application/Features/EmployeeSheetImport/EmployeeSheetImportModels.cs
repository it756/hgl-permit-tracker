using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport;

public enum EmployeeSheetRowStatus
{
    ReadyToCreate,
    PossibleExistingEmployee,
    AlreadyImported,
    Invalid,
    DuplicateInSheet,
    AmbiguousMatch,
    EmployeeIdNotFound
}

public sealed class EmployeeSheetImportPreviewDto
{
    public string SnapshotHash { get; set; } = string.Empty;
    public int DataRowCount { get; set; }
    public int ReadyToCreateCount { get; set; }
    public int PossibleExistingEmployeeCount { get; set; }
    public int AlreadyImportedCount { get; set; }
    public int InvalidCount { get; set; }
    public int DuplicateCount { get; set; }
    public List<EmployeeSheetImportRowDto> Rows { get; set; } = [];
}

public sealed class EmployeeSheetImportRowDto
{
    public int RowNumber { get; set; }
    public EmployeeSheetRowStatus Status { get; set; }
    public string? EmployeeId { get; set; }
    public string? CandidateEmployeeId { get; set; }
    public string? FullName { get; set; }
    public Sex? Sex { get; set; }
    public PermitType? PermitType { get; set; }
    public DateOnly? PermitExpiryDate { get; set; }
    public Subsidiary? Subsidiary { get; set; }
    public string? Qualifications { get; set; }
    public RenewalDecision? RenewalDecision { get; set; }
    public List<string> Errors { get; set; } = [];
}

public sealed class ApplyEmployeeSheetImportRequest
{
    public string SnapshotHash { get; set; } = string.Empty;
    public bool ApplyAllRows { get; set; }
    public List<int> RowNumbers { get; set; } = [];
}

public sealed class EmployeeSheetImportApplyResultDto
{
    public int CreatedCount { get; set; }
    public int LinkedExistingCount { get; set; }
    public int FailedCount { get; set; }
    public List<EmployeeSheetImportApplyRowDto> Rows { get; set; } = [];
}

public sealed class EmployeeSheetImportApplyRowDto
{
    public int RowNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? EmployeeId { get; set; }
    public string? Message { get; set; }
}
