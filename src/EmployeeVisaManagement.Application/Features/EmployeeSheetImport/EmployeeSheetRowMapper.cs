using System.Globalization;
using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Application.Features.EmployeeSheetImport;

internal static class EmployeeSheetRowMapper
{
    private static readonly IReadOnlyDictionary<string, PermitType> PermitTypes =
        new Dictionary<string, PermitType>(StringComparer.Ordinal)
        {
            ["INVESTORSPERMIT"] = PermitType.InvestorPermit,
            ["RESIDENCEPERMIT"] = PermitType.ResidencePermit,
            ["EMPLOYMENTPERMIT"] = PermitType.EmploymentPermit,
            ["BUSINESSVISA"] = PermitType.BusinessVisa,
            ["TEMPORARYPERMIT"] = PermitType.TemporaryPermit,
            ["TEMPORARYEMPLOYMENTPERMIT"] = PermitType.TemporaryEmploymentPermit
        };

    private static readonly IReadOnlyDictionary<string, Subsidiary> Subsidiaries =
        new Dictionary<string, Subsidiary>(StringComparer.Ordinal)
        {
            ["HARVESTGROUP"] = Subsidiary.HarvestGroup,
            ["LABAMBAM"] = Subsidiary.Labambam,
            ["CALGARTHINVESTMENT"] = Subsidiary.CalgarthInvestment,
            ["HGCLOGISTICS"] = Subsidiary.HGCLogistics,
            ["LPGEXTREME"] = Subsidiary.LPGExtreme,
            ["LPGEXTREMELTD"] = Subsidiary.LPGExtreme,
            ["OTHNIELBROOKSINTLLTD"] = Subsidiary.OthnielBrooksInternationalLtd,
            ["EJABALITRADINGLTD"] = Subsidiary.EjabaliTradingLtd,
            ["CALTECHLOGISTICS"] = Subsidiary.CaltechLogistics,
            ["JOLASENERGYLTD"] = Subsidiary.JolasEnergyLtd,
            ["JARA"] = Subsidiary.Jara
        };

    public static HeaderColumns? ReadHeaders(
        IReadOnlyList<string> header,
        out List<string> errors)
    {
        errors = [];
        var columns = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var index = 0; index < header.Count; index++)
        {
            var normalizedHeader = Normalize(header[index]);
            if (normalizedHeader.Length == 0)
                continue;

            if (!columns.TryAdd(normalizedHeader, index))
                errors.Add($"The header '{header[index]}' appears more than once.");
        }

        var requiredHeaders = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["EMPLOYEEID"] = "EmployeeID",
            ["NAME"] = "Name",
            ["SEX"] = "Sex",
            ["PERMITTYPE"] = "Permit Type",
            ["DATEOFEXPIRY"] = "Date of Expiry",
            ["EDUCATIONALQUALIFICATION"] = "Educational Qualification",
            ["APPLIEDUNDERBUSINESSSUBSIDIARY"] = "Applied Under Business Subsidiary",
            ["DECISIONTORENEW"] = "Decision to Renew"
        };

        foreach (var (key, label) in requiredHeaders)
        {
            if (!columns.ContainsKey(key))
                errors.Add($"Required header '{label}' is missing.");
        }

        if (errors.Count > 0)
            return null;

        return new HeaderColumns(
            columns["EMPLOYEEID"],
            columns["NAME"],
            columns["SEX"],
            columns["PERMITTYPE"],
            columns["DATEOFEXPIRY"],
            columns["EDUCATIONALQUALIFICATION"],
            columns["APPLIEDUNDERBUSINESSSUBSIDIARY"],
            columns["DECISIONTORENEW"]);
    }

    public static ParsedEmployeeSheetRow Parse(
        int rowNumber,
        IReadOnlyList<string> cells,
        HeaderColumns columns)
    {
        var errors = new List<string>();

        var employeeId = Read(cells, columns.EmployeeId).Trim();
        if (employeeId.Length > 32)
            errors.Add("EmployeeID cannot exceed 32 characters.");

        var fullName = Read(cells, columns.FullName).Trim();
        if (fullName.Length == 0)
            errors.Add("Name is required.");
        else if (fullName.Length > 200)
            errors.Add("Name cannot exceed 200 characters.");

        Sex? sex = ParseSex(Read(cells, columns.Sex));
        if (sex is null)
            errors.Add("Sex must be M or F.");

        PermitType? permitType = ParsePermitType(Read(cells, columns.PermitType));
        if (permitType is null)
            errors.Add("Permit Type is blank or not recognized.");

        Subsidiary? subsidiary = ParseSubsidiary(
            Read(cells, columns.Subsidiary));
        if (subsidiary is null)
            errors.Add("Applied Under Business Subsidiary is blank or not recognized.");

        var expiryText = Read(cells, columns.PermitExpiryDate).Trim();
        DateOnly? permitExpiryDate = null;
        if (expiryText.Length > 0)
        {
            if (DateOnly.TryParseExact(
                expiryText,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDate))
            {
                permitExpiryDate = parsedDate;
            }
            else if (DateOnly.TryParse(
                expiryText,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces,
                out parsedDate))
            {
                permitExpiryDate = parsedDate;
            }
        }

        var qualification = Read(cells, columns.Qualifications).Trim();
        RenewalDecision? renewalDecision = ParseRenewalDecision(
            Read(cells, columns.RenewalDecision),
            out var renewalError);
        if (renewalError is not null)
            errors.Add(renewalError);

        return new ParsedEmployeeSheetRow(
            rowNumber,
            employeeId.Length == 0 ? null : employeeId,
            fullName,
            sex,
            permitType,
            permitExpiryDate,
            subsidiary,
            qualification.Length == 0 ? null : qualification,
            renewalDecision,
            errors);
    }

    public static string NormalizeIdentityName(string fullName)
    {
        return string.Join(
            ' ',
            fullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();
    }

    public static bool IsBlankRow(IReadOnlyList<string> cells)
    {
        return cells.All(string.IsNullOrWhiteSpace);
    }

    private static string Read(IReadOnlyList<string> cells, int index)
    {
        return index < cells.Count ? cells[index] : string.Empty;
    }

    private static Sex? ParseSex(string value)
    {
        return Normalize(value) switch
        {
            "M" or "MALE" => Sex.Male,
            "F" or "FEMALE" => Sex.Female,
            _ => null
        };
    }

    private static PermitType? ParsePermitType(string value)
    {
        var normalized = Normalize(value);
        if (normalized == "INVESTORSPERMIT" || normalized == "INVESTORPERMIT")
            return PermitType.InvestorPermit;

        return PermitTypes.TryGetValue(normalized, out var permitType)
            ? permitType
            : null;
    }

    private static Subsidiary? ParseSubsidiary(string value)
    {
        return Subsidiaries.TryGetValue(Normalize(value), out var subsidiary)
            ? subsidiary
            : null;
    }

    private static RenewalDecision? ParseRenewalDecision(
        string value,
        out string? error)
    {
        error = null;
        var normalized = Normalize(value);
        if (normalized.Length == 0)
            return null;

        return normalized switch
        {
            "PENDING" => RenewalDecision.Pending,
            "YES" or "RENEW" or "TORENEW" => RenewalDecision.Renew,
            "NO" or "DONOTRENEW" or "NOTRENEW" => RenewalDecision.DoNotRenew,
            _ => InvalidDecision(out error)
        };
    }

    private static RenewalDecision? InvalidDecision(out string? error)
    {
        error = "Decision to Renew must be Pending, Renew, or Do Not Renew.";
        return null;
    }

    private static string Normalize(string value)
    {
        return new string(value
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());
    }
}

internal sealed record HeaderColumns(
    int EmployeeId,
    int FullName,
    int Sex,
    int PermitType,
    int PermitExpiryDate,
    int Qualifications,
    int Subsidiary,
    int RenewalDecision);

internal sealed record ParsedEmployeeSheetRow(
    int RowNumber,
    string? EmployeeId,
    string FullName,
    Sex? Sex,
    PermitType? PermitType,
    DateOnly? PermitExpiryDate,
    Subsidiary? Subsidiary,
    string? Qualifications,
    RenewalDecision? RenewalDecision,
    List<string> Errors)
{
    public string IdentityKey =>
        $"{EmployeeSheetRowMapper.NormalizeIdentityName(FullName)}|{PermitType}";
}
