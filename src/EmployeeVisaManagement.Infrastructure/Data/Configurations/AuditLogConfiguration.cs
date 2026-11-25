using EmployeeVisaManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeVisaManagement.Infrastructure.Data.Configurations;

public class AuditLogConfiguration
    : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", "public");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.EntityType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.EntityId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.Action)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(a => a.PerformedByUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(a => a.PerformedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(a => a.Changes)
            .HasColumnType("jsonb");

        // Useful when retrieving the history of a particular record
        builder.HasIndex(a => new
        {
            a.EntityType,
            a.EntityId,
            a.PerformedAt
        });

        // Useful when retrieving actions performed by a particular HR user
        builder.HasIndex(a => a.PerformedByUserId);

        // The HR user who performed the action
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}