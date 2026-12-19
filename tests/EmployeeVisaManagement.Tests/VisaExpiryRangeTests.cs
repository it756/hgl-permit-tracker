using EmployeeVisaManagement.Domain.Enums;
using Xunit;

namespace EmployeeVisaManagement.Tests;

public sealed class VisaExpiryRangeTests
{
    [Theory]
    [InlineData(61, null)]
    [InlineData(60, "31-60")]
    [InlineData(31, "31-60")]
    [InlineData(30, "15-30")]
    [InlineData(15, "15-30")]
    [InlineData(14, "1-14")]
    [InlineData(1, "1-14")]
    [InlineData(0, "expired-today")]
    [InlineData(-1, null)]
    public void Notification_event_uses_inclusive_ranges(int daysRemaining, string? expected)
    {
        var today = new DateOnly(2026, 12, 17);
        var expiryDate = today.AddDays(daysRemaining);

        Assert.Equal(expected, PermitExpiryRangeResolver.ResolveNotificationEvent(expiryDate, today));
    }

    [Theory]
    [InlineData(60, PermitExpiryRange.Days31To60)]
    [InlineData(31, PermitExpiryRange.Days31To60)]
    [InlineData(30, PermitExpiryRange.Days15To30)]
    [InlineData(15, PermitExpiryRange.Days15To30)]
    [InlineData(14, PermitExpiryRange.Days1To14)]
    [InlineData(1, PermitExpiryRange.Days1To14)]
    [InlineData(0, null)]
    [InlineData(-1, null)]
    [InlineData(61, null)]
    public void Dashboard_range_is_inclusive_and_excludes_expired_dates(
        int daysRemaining,
        PermitExpiryRange? expected)
    {
        var today = new DateOnly(2026, 12, 17);

        Assert.Equal(expected, PermitExpiryRangeResolver.Resolve(today.AddDays(daysRemaining), today));
    }

    [Fact]
    public void Permit_expiring_today_remains_active()
    {
        var today = new DateOnly(2026, 12, 17);

        Assert.Equal(PermitStatus.Active, PermitStatusResolver.Resolve(today, today));
        Assert.Equal(PermitStatus.Expired, PermitStatusResolver.Resolve(today.AddDays(-1), today));
        Assert.Equal(PermitStatus.NotSet, PermitStatusResolver.Resolve(null, today));
    }
}
