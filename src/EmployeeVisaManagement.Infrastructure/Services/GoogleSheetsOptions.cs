namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class GoogleSheetsOptions
{
    public const string SectionName = "GoogleSheets";
    public string SpreadsheetId { get; set; } = string.Empty;
    public string WorksheetName { get; set; } = "Sheet1";
}
