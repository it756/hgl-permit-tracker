using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Queries.PreviewEmployeeSheetImport;

public sealed record PreviewEmployeeSheetImportQuery
    : IRequest<Result<EmployeeSheetImportPreviewDto>>;