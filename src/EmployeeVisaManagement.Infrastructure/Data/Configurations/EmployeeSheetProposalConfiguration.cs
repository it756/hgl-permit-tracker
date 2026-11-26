using EmployeeVisaManagement.Domain.Entities;
using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeVisaManagement.Infrastructure.Data.Configurations;

public sealed class EmployeeSheetProposalConfiguration
    : IEntityTypeConfiguration<EmployeeSheetProposal>
{
    public void Configure(EntityTypeBuilder<EmployeeSheetProposal> builder)
    {
        builder.ToTable("EmployeeSheetProposals", "public");
        builder.HasKey(proposal => proposal.Id);
        builder.Property(proposal => proposal.Type).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(proposal => proposal.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(proposal => proposal.ProposalKey).HasMaxLength(300).IsRequired();
        builder.Property(proposal => proposal.EmployeeId).HasMaxLength(32);
        builder.Property(proposal => proposal.SheetRowNumber);
        builder.Property(proposal => proposal.DatabaseValuesJson).HasColumnType("jsonb");
        builder.Property(proposal => proposal.ProposedValuesJson).HasColumnType("jsonb");
        builder.Property(proposal => proposal.LatestDatabaseValuesJson).HasColumnType("jsonb");
        builder.Property(proposal => proposal.LatestProposedValuesJson).HasColumnType("jsonb");
        builder.Property(proposal => proposal.DatabaseFingerprint).HasMaxLength(64);
        builder.Property(proposal => proposal.ProposedFingerprint).HasMaxLength(64);
        builder.Property(proposal => proposal.LatestDatabaseFingerprint).HasMaxLength(64);
        builder.Property(proposal => proposal.LatestProposedFingerprint).HasMaxLength(64);
        builder.Property(proposal => proposal.SnapshotHash).HasMaxLength(64).IsRequired();
        builder.Property(proposal => proposal.LatestSnapshotHash).HasMaxLength(64);
        builder.Property(proposal => proposal.DetectedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(proposal => proposal.LastDetectedAt).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(proposal => proposal.ReviewedByUserId).HasMaxLength(450);
        builder.Property(proposal => proposal.ReviewedAt).HasColumnType("timestamp with time zone");
        builder.Property(proposal => proposal.ReviewNote).HasMaxLength(1000);

        builder.HasIndex(proposal => new { proposal.Status, proposal.DetectedAt });
        builder.HasIndex(proposal => new { proposal.EmployeeId, proposal.Type, proposal.Status });
        builder.HasIndex(proposal => proposal.ProposalKey)
            .IsUnique()
            .HasFilter("\"Status\" IN ('PendingReview', 'NeedsReview')");
        builder.HasIndex(proposal => proposal.EmployeeRecordId);

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(proposal => proposal.EmployeeRecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(proposal => proposal.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
