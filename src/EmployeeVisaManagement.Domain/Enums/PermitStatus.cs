namespace EmployeeVisaManagement.Domain.Enums;

public enum PermitStatus
{
    NotSet = 0,
    Active = 1,
    Expired = 2
}

public static class PermitStatusResolver
{
    public static PermitStatus Resolve(DateOnly? expiryDate, DateOnly today)
    {
        if (expiryDate is null)
            return PermitStatus.NotSet;

        return expiryDate.Value < today
            ? PermitStatus.Expired
            : PermitStatus.Active;
    }
}
