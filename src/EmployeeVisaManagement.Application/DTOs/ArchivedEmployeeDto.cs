namespace EmployeeVisaManagement.Application.DTOs;

/// <summary>Employee details and archive metadata for archived register entries.</summary>
public sealed class ArchivedEmployeeDto : EmployeeDto
{
    public DateTimeOffset ArchivedAt { get; set; }

    public string ArchivedByName { get; set; } = "Unknown user";
}
