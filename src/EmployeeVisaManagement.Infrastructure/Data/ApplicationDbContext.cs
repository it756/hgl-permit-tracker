using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using EmployeeVisaManagement.Domain.Entities;

namespace EmployeeVisaManagement.Infrastructure.Data;

public class ApplicationDbContext: IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) :
    base(options)
    {
        
    }
    public DbSet<Employee> Employees { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }
    public DbSet<EmployeeSheetProposal> EmployeeSheetProposals { get; set; }
    public DbSet<EmployeeSheetSyncRun> EmployeeSheetSyncRuns { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<RefreshToken> RefreshToken { get; set; }
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
                entity.Property(e => e.FullName).HasMaxLength(200);
            entity.Property(e => e.EnableNotifications).HasDefaultValue(true);
            entity.Property(e => e.Initials).HasMaxLength(5);
        });

        builder.HasDefaultSchema("identity");

        builder.HasSequence<long>("EmployeeIdSequence", "public")
            .StartsAt(1)
            .IncrementsBy(1);

        builder.Entity<Employee>().HasQueryFilter(employee => employee.ArchivedAt == null);

        builder.ApplyConfigurationsFromAssembly(
            typeof(ApplicationDbContext).Assembly);
    }

}
