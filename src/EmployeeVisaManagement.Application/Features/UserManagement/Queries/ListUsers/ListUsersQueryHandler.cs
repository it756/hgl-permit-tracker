using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Queries.ListUsers;

public sealed class ListUsersQueryHandler(IIdentityService identityService)
    : IRequestHandler<ListUsersQuery, Result<List<UserDto>>>
{
    public async Task<Result<List<UserDto>>> Handle(
        ListUsersQuery request,
        CancellationToken cancellationToken) =>
        Result<List<UserDto>>.Success(await identityService.GetAllUsersAsync());
}
