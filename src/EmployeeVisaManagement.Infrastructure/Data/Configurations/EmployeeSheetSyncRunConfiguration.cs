using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeVisaManagement.Infrastructure.Data.Configurations;

public sealed class EmployeeSheetSyncRunConfiguration : IEntityTypeConfiguration<EmployeeSheetSyncRun>
{
    public void Configure(EntityTypeBuilder<EmployeeSheetSyncRun> builder)
    {
        builder.ToTable("EmployeeSheetSyncRuns", "public");
        builder.HasKey(run => run.Id);
        builder.Property(run => run.Trigger).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(run => run.TriggeredByUserId).HasMaxLength(450);
        builder.Property(run => run.StartedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(run => run.CompletedAt).HasColumnType("timestamp with time zone");
        builder.Property(run => run.SnapshotHash).HasMaxLength(64);
        builder.Property(run => run.FailureMessage).HasMaxLength(2000);
        builder.HasIndex(run => run.StartedAt);
        builder.HasIndex(run => new { run.Status, run.StartedAt });
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(run => run.TriggeredByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
