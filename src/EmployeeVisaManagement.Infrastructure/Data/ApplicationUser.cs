using Microsoft.AspNetCore.Identity;

namespace EmployeeVisaManagement.Infrastructure.Data;
public sealed class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool EnableNotifications { get; set; } = true;
    public string Initials { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUpdatedAt { get; set; }
    public bool IsPrimaryAdminHr { get; set; }
}
