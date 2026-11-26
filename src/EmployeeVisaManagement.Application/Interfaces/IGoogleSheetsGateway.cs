namespace EmployeeVisaManagement.Application.Interfaces;

public interface IGoogleSheetsGateway
{
    Task<IReadOnlyList<GoogleSheetRow>> ReadRowsAsync(
        CancellationToken cancellationToken);

    Task WriteEmployeeIdsAsync(
        IReadOnlyCollection<GoogleSheetEmployeeIdWrite> updates,
        CancellationToken cancellationToken);
}

public sealed record GoogleSheetRow(
    int RowNumber,
    IReadOnlyList<string> Values);

public sealed record GoogleSheetEmployeeIdWrite(
    int RowNumber,
    int ColumnNumber,
    string EmployeeId);
