using System.Text.Json;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Shared;
using MediatR;

namespace EmployeeVisaManagement.Application.Features.EmployeeRecord.Commands.ArchiveEmployee;

public sealed class ArchiveEmployeeCommandHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<ArchiveEmployeeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        ArchiveEmployeeCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ArchivedByUserId))
            return Result<bool>.Fail("The authenticated user could not be determined.");

        var employee = await employeeRepository.GetByIdAsync(request.Id, cancellationToken);
        if (employee is null)
            return Result<bool>.Fail("Employee Not Found");

        var archivedAt = DateTimeOffset.UtcNow;
        var before = new
        {
            employee.EmployeeId,
            employee.FullName,
            employee.ArchivedAt,
            employee.ArchivedByUserId,
            employee.UpdatedAt,
            employee.UpdatedByUserId
        };

        employee.Archive(request.ArchivedByUserId, archivedAt);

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
                Action = "Archived",
                PerformedByUserId = request.ArchivedByUserId,
                PerformedAt = archivedAt,
                Changes = JsonSerializer.Serialize(new { before, after })
            },
            cancellationToken);

        return Result<bool>.Success(true);
    }
}
