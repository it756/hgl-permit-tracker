using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.GetEmployeeSheetSyncHistory;

public sealed record GetEmployeeSheetSyncHistoryQuery(int Count)
    : IRequest<Result<List<EmployeeSheetSyncRunDto>>>;