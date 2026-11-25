namespace EmployeeVisaManagement.Shared;

public static class InitialsGenerator
{
    public static string Generate(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var parts = name.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries);

        return string.Concat(
            parts.Select(part => char.ToUpperInvariant(part[0])));
    }
}