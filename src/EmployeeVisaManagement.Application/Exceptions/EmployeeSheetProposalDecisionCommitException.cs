namespace EmployeeVisaManagement.Application.Exceptions;

public sealed class EmployeeSheetProposalDecisionCommitException : Exception
{
    public EmployeeSheetProposalDecisionCommitException(Exception innerException)
        : base("The proposal decision commit outcome could not be established.", innerException)
    {
    }
}
