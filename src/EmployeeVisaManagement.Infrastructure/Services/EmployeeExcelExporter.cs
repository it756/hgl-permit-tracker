using ClosedXML.Excel;
using EmployeeVisaManagement.Application.DTOs;
using EmployeeVisaManagement.Application.Interfaces;
using EmployeeVisaManagement.Domain.Enums;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class EmployeeExcelExporter : IEmployeeExcelExporter
{
    private static readonly string[] Headers =
    [
        "EmployeeID",
        "Name",
        "Sex",
        "Permit Type",
        "Date of Expiry",
        "Educational Qualification",
        "Applied Under Business Subsidiary",
        "Decision to Renew"
    ];

    public byte[] CreateWorkbook(IReadOnlyCollection<EmployeeDto> employees)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Employees");

        for (var column = 0; column < Headers.Length; column++)
        {
            var cell = worksheet.Cell(1, column + 1);
            cell.Value = Headers[column];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightBlue;
        }

        var rowNumber = 2;
        foreach (var employee in employees)
        {
            worksheet.Cell(rowNumber, 1).Value = employee.EmployeeId;
            worksheet.Cell(rowNumber, 2).Value = employee.FullName;
            worksheet.Cell(rowNumber, 3).Value = employee.Sex.ToString();
            worksheet.Cell(rowNumber, 4).Value = PermitLabel(employee.PermitType);
            if (employee.PermitExpiryDate is { } expiryDate)
            {
                worksheet.Cell(rowNumber, 5).Value = expiryDate.ToDateTime(TimeOnly.MinValue);
                worksheet.Cell(rowNumber, 5).Style.DateFormat.Format = "yyyy-mm-dd";
            }
            worksheet.Cell(rowNumber, 6).Value = employee.Qualifications ?? string.Empty;
            worksheet.Cell(rowNumber, 7).Value = SubsidiaryLabel(employee.Subsidiary);
            worksheet.Cell(rowNumber, 8).Value = RenewalDecisionLabel(employee.RenewalDecision);
            rowNumber++;
        }

        worksheet.SheetView.FreezeRows(1);
        worksheet.Range(1, 1, Math.Max(1, rowNumber - 1), Headers.Length).SetAutoFilter();
        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string PermitLabel(PermitType value) => value switch
    {
        PermitType.InvestorPermit => "Investor's Permit",
        PermitType.ResidencePermit => "Residence Permit",
        PermitType.EmploymentPermit => "Employment Permit",
        PermitType.BusinessVisa => "Business Visa",
        PermitType.TemporaryPermit => "Temporary Permit",
        PermitType.TemporaryEmploymentPermit => "Temporary Employment Permit",
        _ => value.ToString()
    };

    private static string SubsidiaryLabel(Subsidiary value) => value switch
    {
        Subsidiary.HarvestGroup => "Harvest Group",
        Subsidiary.Labambam => "Labambam",
        Subsidiary.CalgarthInvestment => "Calgarth Investment",
        Subsidiary.HGCLogistics => "HGC Logistics",
        Subsidiary.LPGExtreme => "LPG Extreme",
        Subsidiary.OthnielBrooksInternationalLtd => "Othniel Brooks Int'l Ltd",
        Subsidiary.EjabaliTradingLtd => "E'jabali Trading Ltd",
        Subsidiary.CaltechLogistics => "Caltech Logistics",
        Subsidiary.JolasEnergyLtd => "Jolas Energy Ltd",
        Subsidiary.Jara => "Jara",
        _ => value.ToString()
    };

    private static string RenewalDecisionLabel(RenewalDecision? value) => value switch
    {
        RenewalDecision.Pending => "Pending",
        RenewalDecision.Renew => "Renew",
        RenewalDecision.DoNotRenew => "Do Not Renew",
        _ => string.Empty
    };
}
