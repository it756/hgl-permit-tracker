using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Application.Exceptions;
using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using System.Runtime.ExceptionServices;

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

    public async Task SaveDecisionWithAuditAsync(
        EmployeeSheetProposal proposal,
        AuditLog auditLog,
        CancellationToken cancellationToken)
    {
        var proposalEntry = context.Entry(proposal);
        var originalValues = proposalEntry.OriginalValues.Clone();
        IDbContextTransaction transaction;
        try
        {
            transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Detach(auditLog);
            RestoreProposal(proposalEntry, originalValues);
            throw;
        }
        catch (Exception beginException)
        {
            Detach(auditLog);
            RestoreProposal(proposalEntry, originalValues);
            throw new EmployeeSheetProposalDecisionTransactionException(beginException);
        }

        Exception? failure = null;
        var commitSucceeded = false;
        try
        {
            await context.AuditLogs.AddAsync(auditLog, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException cancellationException)
        {
            var rollbackException = await TryRollbackAsync(transaction);
            Detach(auditLog);
            if (rollbackException is null)
            {
                RestoreProposal(proposalEntry, originalValues);
                failure = cancellationException;
            }
            else
            {
                Detach(proposal);
                failure = new AggregateException(
                    "Proposal decision cancellation occurred and transaction rollback could not be confirmed.",
                    cancellationException,
                    rollbackException);
            }
        }
        catch (Exception saveException)
        {
            var rollbackException = await TryRollbackAsync(transaction);
            Detach(auditLog);
            if (rollbackException is null)
            {
                RestoreProposal(proposalEntry, originalValues);
                failure = new EmployeeSheetProposalDecisionPersistenceException(saveException);
            }
            else
            {
                Detach(proposal);
                failure = new AggregateException(
                    "Proposal decision persistence failed and transaction rollback could not be confirmed.",
                    saveException,
                    rollbackException);
            }
        }

        if (failure is null)
        {
            try
            {
                await transaction.CommitAsync(cancellationToken);
                commitSucceeded = true;
            }
            catch (Exception commitException)
            {
                Detach(auditLog);
                Detach(proposal);
                failure = new EmployeeSheetProposalDecisionCommitException(commitException);
            }
        }

        try
        {
            await transaction.DisposeAsync();
        }
        catch (Exception disposalException)
        {
            if (failure is null && commitSucceeded)
            {
                Detach(auditLog);
                Detach(proposal);
                failure = new EmployeeSheetProposalDecisionDisposalException(disposalException);
            }
            else if (failure is not null)
            {
                failure = IncludeDisposalFailure(failure, disposalException);
            }
        }

        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private async Task<Exception?> TryRollbackAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private void Detach(object entity)
    {
        var entry = context.Entry(entity);
        if (entry.State != EntityState.Detached)
            entry.State = EntityState.Detached;
    }

    private static void RestoreProposal(
        EntityEntry<EmployeeSheetProposal> proposalEntry,
        PropertyValues originalValues)
    {
        proposalEntry.CurrentValues.SetValues(originalValues);
        proposalEntry.State = EntityState.Unchanged;
    }

    private static Exception IncludeDisposalFailure(Exception failure, Exception disposalException) =>
        failure switch
        {
            EmployeeSheetProposalDecisionPersistenceException persistenceException =>
                new AggregateException(
                    "Decision save failed after confirmed rollback, but transaction disposal also failed; recovery was not attempted.",
                    persistenceException.InnerException ?? persistenceException,
                    disposalException),
            EmployeeSheetProposalDecisionCommitException commitException =>
                new EmployeeSheetProposalDecisionCommitException(
                    new AggregateException(
                        "Decision commit outcome is uncertain and transaction disposal also failed.",
                        commitException.InnerException ?? commitException,
                        disposalException)),
            _ => new AggregateException(
                "Proposal decision failed and transaction disposal also failed.",
                failure,
                disposalException)
        };
}
