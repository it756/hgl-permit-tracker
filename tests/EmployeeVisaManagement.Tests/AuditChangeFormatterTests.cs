using System.Text.Json;
using EmployeeVisaManagement.Application.Features.AuditLogs;

namespace EmployeeVisaManagement.Tests;

public sealed class AuditChangeFormatterTests
{
    [Fact]
    public void Format_resolves_user_ids_and_converts_enum_names_to_numeric_values()
    {
        const string changes = """
            {
              "before": {
                "UpdatedByUserId": "admin-id",
                "PermitType": "EmploymentPermit",
                "Sex": "Female"
              },
              "after": {
                "ArchivedByUserId": "missing-user",
                "RenewalDecision": "DoNotRenew"
              }
            }
            """;
        var userNames = new Dictionary<string, string>
        {
            ["admin-id"] = "Alex Admin"
        };

        var formatted = AuditChangeFormatter.Format(changes, userNames);
        using var document = JsonDocument.Parse(formatted!);
        var before = document.RootElement.GetProperty("before");
        var after = document.RootElement.GetProperty("after");

        Assert.Equal("Alex Admin", before.GetProperty("UpdatedByUserId").GetString());
        Assert.Equal(3, before.GetProperty("PermitType").GetInt32());
        Assert.Equal(2, before.GetProperty("Sex").GetInt32());
        Assert.Equal("missing-user", after.GetProperty("ArchivedByUserId").GetString());
        Assert.Equal(3, after.GetProperty("RenewalDecision").GetInt32());
    }

    [Fact]
    public void FindUserIds_returns_ids_from_nested_audit_changes()
    {
        const string changes = """{"before":{"UpdatedByUserId":"admin-id"},"after":{"ArchivedByUserId":"reviewer-id"}}""";

        var userIds = AuditChangeFormatter.FindUserIds(changes);

        Assert.Equal(
            ["admin-id", "reviewer-id"],
            userIds.OrderBy(userId => userId, StringComparer.Ordinal));
    }
}
