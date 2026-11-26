using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EmployeeVisaManagement.Infrastructure.Repositories;

public sealed class EmployeeSheetProposalRepository(ApplicationDbContext context)
    : IEmployeeSheetProposalRepository
{
    public Task<List<EmployeeSheetProposal>> GetAllAsync(CancellationToken cancellationToken) =>
        context.EmployeeSheetProposals
            .OrderByDescending(proposal => proposal.DetectedAt)
            .ToListAsync(cancellationToken);

    public Task<EmployeeSheetProposal?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.EmployeeSheetProposals
            .FirstOrDefaultAsync(proposal => proposal.Id == id, cancellationToken);

    public async Task AddAsync(EmployeeSheetProposal proposal, CancellationToken cancellationToken) =>
        await context.EmployeeSheetProposals.AddAsync(proposal, cancellationToken);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await context.AuditLogs.AddAsync(auditLog, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken) =>
        await context.SaveChangesAsync(cancellationToken);
}
