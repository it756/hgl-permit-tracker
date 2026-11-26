using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync;

public sealed record PreviewEmployeeSheetSyncQuery
    : IRequest<Result<EmployeeSheetSyncPreviewDto>>;