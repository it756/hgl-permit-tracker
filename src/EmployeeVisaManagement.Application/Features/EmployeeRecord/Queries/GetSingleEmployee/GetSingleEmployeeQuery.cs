using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Queries.GetSingleEmployee;

public record GetSingleEmployeeQuery(Guid Id)
    : IRequest<Result<EmployeeDto>>;
