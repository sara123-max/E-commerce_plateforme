using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(n => n.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(n => n.RecipientUserId).HasMaxLength(450);
        builder.Property(n => n.Destination).HasMaxLength(Notification.DestinationMaxLength);
        builder.Property(n => n.Title).HasMaxLength(Notification.TitleMaxLength).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(Notification.BodyMaxLength).IsRequired();
        builder.Property(n => n.Link).HasMaxLength(Notification.LinkMaxLength);
        builder.Property(n => n.DedupeKey).HasMaxLength(Notification.DedupeKeyMaxLength).IsRequired();
        builder.Property(n => n.LastError).HasMaxLength(Notification.LastErrorMaxLength);

        // The same event never creates the same notification twice in a shop.
        builder.HasIndex(n => new { n.StoreId, n.DedupeKey }).IsUnique();

        // The bell: my notifications in this shop, newest first.
        builder.HasIndex(n => new { n.StoreId, n.RecipientUserId, n.CreatedAt });

        // The outbox worker: only the messages still to send.
        builder.HasIndex(n => n.NextAttemptAt)
            .HasDatabaseName("IX_Notifications_NextAttemptAt_Pending")
            .HasFilter($"\"Status\" = '{nameof(NotificationStatus.Pending)}'");
    }
}
