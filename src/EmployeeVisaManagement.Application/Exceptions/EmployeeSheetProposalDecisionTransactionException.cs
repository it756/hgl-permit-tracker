namespace EmployeeVisaManagement.Application.Exceptions;

public sealed class EmployeeSheetProposalDecisionTransactionException : Exception
{
    public EmployeeSheetProposalDecisionTransactionException(Exception innerException)
        : base("The proposal decision transaction could not be started.", innerException)
    {
    }
}
