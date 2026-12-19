using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class StoreMemberConfiguration : IEntityTypeConfiguration<StoreMember>
{
    public void Configure(EntityTypeBuilder<StoreMember> builder)
    {
        builder.HasOne(m => m.Store)
            .WithMany()
            .HasForeignKey(m => m.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Deleting an account must be an explicit process (Phase 2), never a silent cascade.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // An account appears at most once per shop.
        builder.HasIndex(m => new { m.StoreId, m.UserId }).IsUnique();

        // Exactly one Owner per shop (Role is stored as text).
        builder.HasIndex(m => m.StoreId, "IX_StoreMembers_StoreId_Owner")
            .IsUnique()
            .HasFilter("\"Role\" = 'Owner'");

        // "Which shops does this account belong to?" (login, shop switcher).
        builder.HasIndex(m => m.UserId);
    }
}
