using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class StaffInvitationConfiguration : IEntityTypeConfiguration<StaffInvitation>
{
    public void Configure(EntityTypeBuilder<StaffInvitation> builder)
    {
        builder.HasOne(i => i.Store)
            .WithMany()
            .HasForeignKey(i => i.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The inviter's account must exist; deleting an account is an explicit process, never a cascade.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(i => i.InvitedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.Contact).HasMaxLength(256).IsRequired();
        builder.Property(i => i.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(i => i.AcceptedByUserId).HasMaxLength(450);
        builder.Property(i => i.RevokedByUserId).HasMaxLength(450);

        // The link is looked up by the hash of its token (platform-wide, before any shop is known).
        builder.HasIndex(i => i.TokenHash).IsUnique();

        // At most one PENDING invitation per contact and shop (also settles two simultaneous invitations).
        builder.HasIndex(i => new { i.StoreId, i.Contact }, "IX_StaffInvitations_StoreId_Contact_Pending")
            .IsUnique()
            .HasFilter("\"Status\" = 'Pending'");

        // Team page and seat counting: the shop's invitations by status.
        builder.HasIndex(i => new { i.StoreId, i.Status });
    }
}
