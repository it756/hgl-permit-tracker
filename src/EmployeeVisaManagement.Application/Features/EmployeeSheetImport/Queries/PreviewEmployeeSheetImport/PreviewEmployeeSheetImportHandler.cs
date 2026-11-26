using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.CreateEmployee;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

using EmployeeVisaManagement.Application.Features.EmployeeSheetImport;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport.Queries.PreviewEmployeeSheetImport;

public sealed class PreviewEmployeeSheetImportHandler(
    IGoogleSheetsGateway sheets,
    IEmployeeRepository employees,
    IEmployeeSheetSyncCheckLock checkLock)
    : IRequestHandler<PreviewEmployeeSheetImportQuery, Result<EmployeeSheetImportPreviewDto>>
{
    public async Task<Result<EmployeeSheetImportPreviewDto>> Handle(
        PreviewEmployeeSheetImportQuery request,
        CancellationToken cancellationToken)
    {
        await using var checkLease = await checkLock.AcquireAsync(cancellationToken);
        var rows = await sheets.ReadRowsAsync(cancellationToken);
        return Result<EmployeeSheetImportPreviewDto>.Success(
            await EmployeeSheetImportAnalyzer.AnalyzeAsync(
                rows, employees, cancellationToken));
    }
}
