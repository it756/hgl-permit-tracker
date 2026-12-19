using EmployeeVisaManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EmployeeVisaManagement.Infrastructure.Data.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", "public");
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.UserId).HasMaxLength(450).IsRequired();
        builder.Property(notification => notification.Type).HasMaxLength(50).IsRequired();
        builder.Property(notification => notification.Title).HasMaxLength(250).IsRequired();
        builder.Property(notification => notification.Message).HasMaxLength(2000).IsRequired();
        builder.Property(notification => notification.DeduplicationKey).HasMaxLength(500).IsRequired();
        builder.Property(notification => notification.DeliveryStatus).HasMaxLength(20).HasDefaultValue("Pending").IsRequired();
        builder.Property(notification => notification.LastFailure).HasMaxLength(2000);
        builder.Property(notification => notification.ClaimId);
        builder.HasIndex(notification => notification.DeduplicationKey).IsUnique();
        builder.HasIndex(notification => new { notification.UserId, notification.CreatedAt });
        builder.HasIndex(notification => new { notification.UserId, notification.Type, notification.DeliveryStatus, notification.LeaseUntil });
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(notification => notification.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
