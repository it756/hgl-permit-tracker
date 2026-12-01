using System.Text.Json;
using System.Text.Json.Nodes;
using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.Features.AuditLogs;

public static class AuditChangeFormatter
{
    private static readonly IReadOnlyDictionary<string, Type> EnumTypes =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(PermitStatus)] = typeof(PermitStatus),
            [nameof(PermitType)] = typeof(PermitType),
            [nameof(RenewalDecision)] = typeof(RenewalDecision),
            [nameof(Sex)] = typeof(Sex),
            [nameof(Subsidiary)] = typeof(Subsidiary)
        };

    public static IReadOnlyCollection<string> FindUserIds(string? changes)
    {
        if (string.IsNullOrWhiteSpace(changes))
            return [];

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(changes);
        }
        catch (JsonException)
        {
            return [];
        }

        var userIds = new HashSet<string>(StringComparer.Ordinal);
        CollectUserIds(root, userIds);
        return userIds;
    }

    public static string? Format(
        string? changes,
        IReadOnlyDictionary<string, string> userNames)
    {
        if (string.IsNullOrWhiteSpace(changes))
            return changes;

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(changes);
        }
        catch (JsonException)
        {
            return changes;
        }

        if (root is null)
            return changes;

        FormatNode(root, userNames);
        return root.ToJsonString();
    }

    private static void CollectUserIds(JsonNode? node, ISet<string> userIds)
    {
        if (node is JsonObject jsonObject)
        {
            foreach (var (key, value) in jsonObject)
            {
                if (key.EndsWith("UserId", StringComparison.OrdinalIgnoreCase) &&
                    value is JsonValue jsonValue &&
                    jsonValue.TryGetValue<string>(out var userId) &&
                    !string.IsNullOrWhiteSpace(userId))
                {
                    userIds.Add(userId);
                }

                CollectUserIds(value, userIds);
            }
        }
        else if (node is JsonArray jsonArray)
        {
            foreach (var value in jsonArray)
                CollectUserIds(value, userIds);
        }
    }

    private static void FormatNode(JsonNode? node, IReadOnlyDictionary<string, string> userNames)
    {
        if (node is JsonObject jsonObject)
        {
            foreach (var (key, value) in jsonObject.ToList())
            {
                if (value is JsonValue jsonValue &&
                    jsonValue.TryGetValue<string>(out var textValue))
                {
                    if (key.EndsWith("UserId", StringComparison.OrdinalIgnoreCase) &&
                        userNames.TryGetValue(textValue, out var userName))
                    {
                        jsonObject[key] = userName;
                        continue;
                    }

                    if (EnumTypes.TryGetValue(key, out var enumType) &&
                        TryGetEnumNumber(enumType, textValue, out var enumNumber))
                    {
                        jsonObject[key] = enumNumber;
                        continue;
                    }
                }

                FormatNode(value, userNames);
            }
        }
        else if (node is JsonArray jsonArray)
        {
            foreach (var value in jsonArray)
                FormatNode(value, userNames);
        }
    }

    private static bool TryGetEnumNumber(Type enumType, string value, out int number)
    {
        number = default;
        if (!Enum.TryParse(enumType, value, ignoreCase: true, out var enumValue) ||
            enumValue is null ||
            !Enum.IsDefined(enumType, enumValue))
        {
            return false;
        }

        number = Convert.ToInt32(enumValue);
        return true;
    }
}
