using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Application.Interfaces;

public interface IEmployeeSheetProposalRepository
{
    Task<List<EmployeeSheetProposal>> GetAllAsync(CancellationToken cancellationToken);
    Task<EmployeeSheetProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(EmployeeSheetProposal proposal, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveDecisionWithAuditAsync(
        EmployeeSheetProposal proposal,
        AuditLog auditLog,
        CancellationToken cancellationToken);
}
