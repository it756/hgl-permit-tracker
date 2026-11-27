# Google Sheets integration setup

The API uses Google Application Default Credentials (ADC) to access Google
Sheets. `GoogleSheetsGateway` requests the Sheets API `spreadsheets` scope,
reads values from columns A through Z of the configured worksheet, and writes
employee IDs back to individual cells. The Google identity therefore needs
access to the spreadsheet and permission to edit it.

## 1. Configure the spreadsheet

The API reads these values from the `GoogleSheets` configuration section:

| Key | Purpose |
| --- | --- |
| `SpreadsheetId` | ID from the spreadsheet URL, between `/d/` and `/edit`. Required. |
| `WorksheetName` | Exact name of the worksheet tab. Defaults to `Sheet1`. |

For local development, the API project already has a User Secrets ID. From the
repository root, set the values without adding them to a tracked settings file:

```powershell
dotnet user-secrets set "GoogleSheets:SpreadsheetId" "<spreadsheet-id>" --project src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
dotnet user-secrets set "GoogleSheets:WorksheetName" "Sheet1" --project src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
```

ASP.NET Core loads User Secrets when the API runs in the `Development`
environment. Alternatively, set environment variables in the same PowerShell
session that starts the API:

```powershell
$env:GoogleSheets__SpreadsheetId = "<spreadsheet-id>"
$env:GoogleSheets__WorksheetName = "Sheet1"
```

## 2. Provide ADC credentials locally

For local development with a service account:

1. In Google Cloud, select or create a project and enable the **Google Sheets
   API**.
2. Create a service account for the API.
3. If your organization permits service-account keys, create a JSON key and
   store it outside the repository in a protected location. Do not commit the
   key or put it in `appsettings*.json`.
4. Set `GOOGLE_APPLICATION_CREDENTIALS` to the JSON key's full path before
   starting the API:

   ```powershell
   $env:GOOGLE_APPLICATION_CREDENTIALS = "C:\secure\employee-visa-management-service-account.json"
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   dotnet run --project src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
   ```

The variable must be set in the process environment of the API. Setting it in
one terminal does not configure a separately launched process.

## 3. Grant spreadsheet access

Open the service-account JSON and copy its `client_email` value. Share the
spreadsheet with that address and grant **Editor** access. The gateway needs
to read sheet values and write employee IDs; enabling the API or granting the
service account a cloud project role does not by itself grant access to the
spreadsheet file.

Share only the spreadsheet the application needs. The `spreadsheets` OAuth
scope is read/write, while sharing the file with the service-account address
limits which spreadsheet files that identity can access.

## Production credentials

When running on Google Cloud, prefer attaching a service account to the
workload and let ADC obtain credentials from the environment. Avoid creating a
downloadable JSON key for production. The attached service account must still
be granted Editor access to the spreadsheet.

## Verify and troubleshoot

- Confirm the spreadsheet ID and worksheet tab name are correct. A missing
  `GoogleSheets:SpreadsheetId` causes the gateway to fail when it is created.
- If Google returns a permission error, confirm that the Sheets API is enabled
  and that the spreadsheet is shared with the ADC identity as an Editor.
- If ADC cannot find credentials locally, confirm that
  `GOOGLE_APPLICATION_CREDENTIALS` points to an existing, readable JSON key
  and that it was set in the API process environment.
- If the worksheet is not found, check the exact worksheet tab name; matching
  is based on the configured name.
