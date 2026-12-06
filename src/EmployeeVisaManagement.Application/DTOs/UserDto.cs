namespace EmployeeVisaManagement.Application.DTOs;

using System.Text.Json.Serialization;

public sealed class UserDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public bool IsPrimaryAdminHr { get; set; }
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; } = true;
    [JsonIgnore]
    public string SecurityStamp { get; set; } = string.Empty;
    public bool EnableNotifications { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUpdatedAt { get; set; }
}
