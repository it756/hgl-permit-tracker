using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.UserManagement.Queries.ListUsers;

public sealed record ListUsersQuery : IRequest<Result<List<UserDto>>>;
