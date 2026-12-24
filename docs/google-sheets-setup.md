# Google Sheets integration setup

`GoogleSheetsGateway` reads spreadsheet settings from the API's `GoogleSheets`
configuration section. It reads and writes worksheet values through the Google
Sheets API using a service-account credential created from JSON text in the
`GOOGLE_SERVICE_ACCOUNT_JSON` process environment variable. It does not use
Application Default Credentials (ADC) or read a credential file path.

The gateway requests the Sheets `spreadsheets` scope, reads columns A through
Z from the configured worksheet, and writes generated employee IDs back to
sheet cells. The service-account identity must have access to the spreadsheet
with permission to edit it.

## 1. Configure the spreadsheet

The API reads these values from the `GoogleSheets` configuration section:

| Key | Purpose |
| --- | --- |
| `SpreadsheetId` | ID from the spreadsheet URL, between `/d/` and `/edit`. Required when the gateway is constructed. |
| `WorksheetName` | Exact worksheet tab name. Optional; defaults to `Sheet1`. |

For local development, the API project has a User Secrets ID. From the
repository root, save the spreadsheet settings outside tracked files:

```powershell
dotnet user-secrets set "GoogleSheets:SpreadsheetId" "<spreadsheet-id>" --project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
dotnet user-secrets set "GoogleSheets:WorksheetName" "Sheet1" --project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
```

ASP.NET Core loads User Secrets when the API runs in the `Development`
environment. You can also provide these settings to the API process using
`GoogleSheets__SpreadsheetId` and `GoogleSheets__WorksheetName`.

## 2. Configure service-account credentials

1. In Google Cloud, select or create a project and enable the **Google Sheets
   API**.
2. Create a service account for the API. Create and download a JSON key only
   if your organization's policy permits service-account keys.
3. Store the JSON key securely outside the repository. Do not commit it or put
   it in a tracked settings file.
4. Set `GOOGLE_SERVICE_ACCOUNT_JSON` in the API process environment to the
   **contents** of the JSON key file, not its path. For example, use your
   platform's private secret facility or load the file contents into the
   process environment locally. Ensure the value is present in the same
   process that runs the API.

The gateway parses this value as service-account JSON during construction. A
missing, malformed, or non-service-account JSON value prevents the gateway
from being created. Setting `GOOGLE_APPLICATION_CREDENTIALS` to a file path,
or attaching an ADC identity without providing the JSON setting, does not
satisfy this implementation.

## 3. Grant spreadsheet access

Open the service-account JSON securely and copy its `client_email` value.
Share the spreadsheet with that address and grant **Editor** access. Enabling
the Sheets API or granting the service account a general cloud project role
does not by itself grant access to the spreadsheet file.

Share only the spreadsheet the application needs. The API scope permits read
and write operations, while sharing the file with the service-account address
limits which spreadsheet files that identity can access.

## Deployment

The current gateway requires the service-account JSON contents at runtime, so
configure `GOOGLE_SERVICE_ACCOUNT_JSON` using the deployment platform's private
secret facility. The service-account identity still needs Editor access to the
spreadsheet. Do not put the JSON in the Docker image, source control, or public
build arguments. Workload identity/ADC alone is not supported by the current
gateway implementation.

## Verify and troubleshoot

- Confirm the spreadsheet ID and worksheet tab name. A missing
  `GoogleSheets:SpreadsheetId` causes the gateway to fail when it is created.
- Confirm `GOOGLE_SERVICE_ACCOUNT_JSON` is set in the API process and contains
  the JSON document itself rather than a path to a file.
- If credential parsing fails, verify the JSON is a service-account key
  document and that its value was not truncated or altered by the secret
  storage mechanism.
- If Google returns a permission error, confirm the Sheets API is enabled and
  the spreadsheet is shared with the service account's `client_email` as an
  Editor.
- If the worksheet is not found, check the exact worksheet tab name. Matching
  uses the configured name, or `Sheet1` when omitted.

## EF Core design-time configuration note

`ApplicationDbContextFactory` does not load User Secrets. For EF CLI commands,
provide the database connection using a configuration source the factory
loads: API JSON settings or process environment variables. The factory also
resolves the API settings directory relative to its current working directory;
the repository's EF commands are documented and verified when run from the
repository root with the API and Infrastructure projects passed explicitly.
