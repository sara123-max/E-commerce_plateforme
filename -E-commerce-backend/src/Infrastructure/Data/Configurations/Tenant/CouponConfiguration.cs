using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(c => c.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(c => c.Code).HasMaxLength(Coupon.CodeMaxLength).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Coupons_Value", "\"Value\" > 0");
            // The database itself refuses more uses than allowed, whatever the code does.
            t.HasCheckConstraint("CK_Coupons_Uses", "\"UsedCount\" >= 0 AND (\"MaxUses\" IS NULL OR \"UsedCount\" <= \"MaxUses\")");
            t.HasCheckConstraint("CK_Coupons_Dates", "\"StartsOn\" IS NULL OR \"EndsOn\" IS NULL OR \"EndsOn\" >= \"StartsOn\"");
        });

        // A code is unique PER SHOP (CLAUDE.md §5): two shops can both have "ETE2026".
        builder.HasIndex(c => new { c.StoreId, c.Code }).IsUnique();
    }
}
