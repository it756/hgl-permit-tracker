namespace EmployeeVisaManagement.Application.Exceptions;

public sealed class EmployeeIdConflictException : Exception
{
    public const string UserMessage = "An employee with this Employee ID already exists.";

    public EmployeeIdConflictException() : base(UserMessage)
    {
    }
}
