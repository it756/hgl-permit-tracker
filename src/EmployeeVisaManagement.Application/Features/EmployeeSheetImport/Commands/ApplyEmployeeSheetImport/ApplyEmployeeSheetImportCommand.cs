using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Commands.ApplyEmployeeSheetImport;

public sealed record ApplyEmployeeSheetImportCommand(
    string SnapshotHash,
    IReadOnlyCollection<int> RowNumbers,
    bool ApplyAllRows,
    string CreatedByUserId)
    : IRequest<Result<EmployeeSheetImportApplyResultDto>>;