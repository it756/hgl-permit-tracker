namespace EmployeeVisaManagement.Infrastructure.Services;

public sealed class NotificationEmailOptions
{
    public const string SectionName = "EmailSettings";
    public string SmtpServer { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = string.Empty;
    public string SenderName { get; set; } = "Employee Visa Management";
}
