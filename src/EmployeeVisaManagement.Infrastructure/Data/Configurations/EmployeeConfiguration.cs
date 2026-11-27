using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeVisaManagement.Infrastructure.Data.Configurations;

public class EmployeeConfiguration
    : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees", "public");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EmployeeId)
            .IsRequired()
            .HasMaxLength(32);

        builder.HasIndex(e => e.EmployeeId)
            .IsUnique();

        builder.Property(e => e.FullName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Sex)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(e => e.PermitType)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(e => e.PermitExpiryDate)
            .HasColumnType("date")
            .IsRequired(false);

        builder.Property(e => e.Subsidiary)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(e => e.RenewalDecision)
            .HasConversion<string>()
            .IsRequired(false);

        builder.Property(e => e.Qualifications)
            .HasColumnType("text")
            .IsRequired(false);

        // Creation audit metadata
        builder.Property(e => e.CreatedByUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.CreatedAt)
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // Update audit metadata
        builder.Property(e => e.UpdatedByUserId)
            .HasMaxLength(450);

        builder.Property(e => e.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(e => e.ArchivedByUserId)
            .HasMaxLength(450);

        builder.Property(e => e.ArchivedAt)
            .HasColumnType("timestamp with time zone");

        // User who created the employee
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // User who last updated the employee
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.ArchivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
