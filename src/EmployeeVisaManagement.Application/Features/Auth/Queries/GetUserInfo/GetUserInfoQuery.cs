using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.Auth.Queries.GetUserInfo;

public record GetUserInfoQuery(string UserId)
    : IRequest<Result<UserDto>>;