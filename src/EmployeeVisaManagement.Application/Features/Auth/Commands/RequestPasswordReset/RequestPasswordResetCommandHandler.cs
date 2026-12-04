using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.RequestPasswordReset;

public sealed class RequestPasswordResetCommandHandler(IPasswordResetService passwordResetService)
    : IRequestHandler<RequestPasswordResetCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        RequestPasswordResetCommand request,
        CancellationToken cancellationToken)
    {
        await passwordResetService.RequestPasswordResetAsync(request.Email, cancellationToken);
        return Result<bool>.Success(true);
    }
}
