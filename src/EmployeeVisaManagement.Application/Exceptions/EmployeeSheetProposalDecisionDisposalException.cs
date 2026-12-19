namespace EmployeeVisaManagement.Application.Exceptions;

public sealed class EmployeeSheetProposalDecisionDisposalException : Exception
{
    public EmployeeSheetProposalDecisionDisposalException(Exception innerException)
        : base("The proposal decision committed, but transaction disposal failed.", innerException)
    {
    }
}
