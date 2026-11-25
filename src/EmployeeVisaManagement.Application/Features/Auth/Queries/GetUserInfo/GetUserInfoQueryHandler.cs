using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Queries.GetUserInfo;

public class GetUserInfoQueryHandler(
    IIdentityService identityService)
    : IRequestHandler<GetUserInfoQuery, Result<UserDto>>
{
    public async Task<Result<UserDto>> Handle(
        GetUserInfoQuery request,
        CancellationToken cancellationToken)
    {
        var user = await identityService.GetUserByIdAsync(request.UserId);

        if (user is null)
            return Result<UserDto>.Fail("User Not Found");

        return Result<UserDto>.Success(user);
    }
}