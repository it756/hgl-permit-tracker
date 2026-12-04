using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Commands.ResetPassword;

public sealed class ResetPasswordCommandHandler(IPasswordResetService passwordResetService)
    : IRequestHandler<ResetPasswordCommand, Result<bool>>
{
    public Task<Result<bool>> Handle(
        ResetPasswordCommand request,
        CancellationToken cancellationToken) =>
        passwordResetService.ResetPasswordAsync(
            request.Email,
            request.Token,
            request.NewPassword,
            cancellationToken);
}
