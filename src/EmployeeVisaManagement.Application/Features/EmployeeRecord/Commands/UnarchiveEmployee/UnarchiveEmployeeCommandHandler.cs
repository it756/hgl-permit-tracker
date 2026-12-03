using System.Text.Json;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.UnarchiveEmployee;

public sealed class UnarchiveEmployeeCommandHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<UnarchiveEmployeeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        UnarchiveEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UnarchivedByUserId))
            return Result<bool>.Fail("The authenticated user could not be determined.");

        var employee = await employeeRepository.GetByIdIncludingArchivedAsync(
            request.Id,
            cancellationToken);
        if (employee is null)
            return Result<bool>.Fail("Employee Not Found");

        if (!employee.ArchivedAt.HasValue)
            return Result<bool>.Fail("Employee is not archived.");

        var unarchivedAt = DateTimeOffset.UtcNow;
        var before = new
        {
            employee.EmployeeId,
            employee.FullName,
            employee.ArchivedAt,
            employee.ArchivedByUserId,
            employee.UpdatedAt,
            employee.UpdatedByUserId
        };

        employee.Unarchive(request.UnarchivedByUserId, unarchivedAt);

        var after = new
        {
            employee.EmployeeId,
            employee.FullName,
            employee.ArchivedAt,
            employee.ArchivedByUserId,
            employee.UpdatedAt,
            employee.UpdatedByUserId
        };

        await employeeRepository.UpdateWithAuditAsync(
            employee,
            new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = "Employee",
                EntityId = employee.EmployeeId,
                Action = "Unarchived",
                PerformedByUserId = request.UnarchivedByUserId,
                PerformedAt = unarchivedAt,
                Changes = JsonSerializer.Serialize(new { before, after })
            },
            cancellationToken);

        return Result<bool>.Success(true);
    }
}
