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

public enum PermitExpiryRange
{
    Days1To14 = 1,
    Days15To30 = 2,
    Days31To60 = 3
}

public static class PermitExpiryRangeResolver
{
    public static PermitExpiryRange? Resolve(DateOnly? expiryDate, DateOnly today)
    {
        if (!expiryDate.HasValue)
            return null;

        var daysRemaining = expiryDate.Value.DayNumber - today.DayNumber;
        return daysRemaining switch
        {
            >= 1 and <= 14 => PermitExpiryRange.Days1To14,
            >= 15 and <= 30 => PermitExpiryRange.Days15To30,
            >= 31 and <= 60 => PermitExpiryRange.Days31To60,
            _ => null
        };
    }

    public static string? ResolveNotificationEvent(DateOnly? expiryDate, DateOnly today)
    {
        if (!expiryDate.HasValue)
            return null;

        var daysRemaining = expiryDate.Value.DayNumber - today.DayNumber;
        return daysRemaining switch
        {
            >= 31 and <= 60 => "31-60",
            >= 15 and <= 30 => "15-30",
            >= 1 and <= 14 => "1-14",
            0 => "expired-today",
            _ => null
        };
    }
}
