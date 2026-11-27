using EmployeeVisaManagement.Domain.Enums;
using EmployeeVisaManagement.Shared;

namespace EmployeeVisaManagement.Tests;

public sealed class PermitStatusResolverTests
{
    [Fact]
    public void Resolve_returns_not_set_when_expiry_date_is_missing()
    {
        var status = PermitStatusResolver.Resolve(null, new DateOnly(2026, 11, 27));

        Assert.Equal(PermitStatus.NotSet, status);
    }

    [Fact]
    public void Resolve_keeps_permit_active_through_its_expiry_date()
    {
        var today = new DateOnly(2026, 11, 27);

        Assert.Equal(PermitStatus.Active, PermitStatusResolver.Resolve(today, today));
        Assert.Equal(PermitStatus.Active, PermitStatusResolver.Resolve(today.AddDays(1), today));
    }

    [Fact]
    public void Resolve_marks_permit_expired_after_its_expiry_date()
    {
        var today = new DateOnly(2026, 11, 27);

        Assert.Equal(PermitStatus.Expired, PermitStatusResolver.Resolve(today.AddDays(-1), today));
    }

    [Fact]
    public void InitialsGenerator_ignores_repeated_spaces_and_empty_names()
    {
        Assert.Equal("KC", InitialsGenerator.Generate("  kechi   chukwu  "));
        Assert.Equal(string.Empty, InitialsGenerator.Generate("   "));
    }
}
