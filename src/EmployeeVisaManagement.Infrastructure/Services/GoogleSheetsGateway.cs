using EmployeeVisaManagement.Application.Interfaces;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Options;

namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class GoogleSheetsGateway : IGoogleSheetsGateway
{
    private readonly SheetsService _service;
    private readonly GoogleSheetsOptions _options;

public GoogleSheetsGateway(IOptions<GoogleSheetsOptions> options)
{
    _options = options.Value;

    if (string.IsNullOrWhiteSpace(_options.SpreadsheetId))
        throw new InvalidOperationException("GoogleSheets:SpreadsheetId is not configured.");

    var serviceAccountJson = Environment.GetEnvironmentVariable("GOOGLE_SERVICE_ACCOUNT_JSON");

    if (string.IsNullOrWhiteSpace(serviceAccountJson))
        throw new InvalidOperationException("Google service account credentials are not configured.");

    var credential = CredentialFactory
    .FromJson<ServiceAccountCredential>(serviceAccountJson)
    .ToGoogleCredential()
    .CreateScoped(SheetsService.Scope.Spreadsheets);

    _service = new SheetsService(new BaseClientService.Initializer
    {
        HttpClientInitializer = credential,
        ApplicationName = "Employee Visa Management"
    });
}

    public async Task<IReadOnlyList<GoogleSheetRow>> ReadRowsAsync(CancellationToken cancellationToken)
    {
        var range = $"'{EscapeSheetName(_options.WorksheetName)}'!A1:Z";
        var response = await _service.Spreadsheets.Values.Get(_options.SpreadsheetId, range)
            .ExecuteAsync(cancellationToken);
        var values = response.Values ?? [];
        return values.Select((row, index) => new GoogleSheetRow(
            index + 1,
            row.Select(value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty).ToArray()))
            .ToArray();
    }

    public async Task WriteEmployeeIdsAsync(
        IReadOnlyCollection<GoogleSheetEmployeeIdWrite> updates,
        CancellationToken cancellationToken)
    {
        if (updates.Count == 0)
            return;
        var data = updates.Select(update => new ValueRange
        {
            Range = $"'{EscapeSheetName(_options.WorksheetName)}'!{ColumnName(update.ColumnNumber)}{update.RowNumber}",
            Values = new List<IList<object>> { new List<object> { update.EmployeeId } }
        }).ToList();

        var request = _service.Spreadsheets.Values.BatchUpdate(
            new BatchUpdateValuesRequest { ValueInputOption = "RAW", Data = data },
            _options.SpreadsheetId);
        await request.ExecuteAsync(cancellationToken);
    }

    private static string EscapeSheetName(string name) => name.Replace("'", "''", StringComparison.Ordinal);

    private static string ColumnName(int columnNumber)
    {
        if (columnNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(columnNumber));
        var name = string.Empty;
        while (columnNumber > 0)
        {
            columnNumber--;
            name = (char)('A' + columnNumber % 26) + name;
            columnNumber /= 26;
        }
        return name;
    }
}
