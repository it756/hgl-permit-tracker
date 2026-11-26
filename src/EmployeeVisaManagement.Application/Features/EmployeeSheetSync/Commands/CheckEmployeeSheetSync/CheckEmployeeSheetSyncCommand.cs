using EmployeeVisaManagement.Application.Behaviors;
using EmployeeVisaManagement.Application.Features.EmployeeSheetSync;
using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Commands.CheckEmployeeSheetSync;

public sealed record CheckEmployeeSheetSyncCommand(
    EmployeeSheetSyncTrigger Trigger,
    string? TriggeredByUserId)
    : IRequest<Result<EmployeeSheetSyncPreviewDto>>, IFailureLoggedByOperationHandler;