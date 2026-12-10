namespace EmployeeVisaManagement.Application.Exceptions;

public sealed class EmployeeSheetProposalDecisionPersistenceException : Exception
{
    public EmployeeSheetProposalDecisionPersistenceException(Exception innerException)
        : base("The proposal decision could not be persisted and the transaction was rolled back.", innerException)
    {
    }
}
