using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(o => o.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Target of the composite foreign keys of the order's lines, history and payment (same shop).
        builder.HasAlternateKey(o => new { o.Id, o.StoreId });

        // The customer of the SAME shop. A customer with orders cannot be deleted.
        builder.HasOne(o => o.Customer)
            .WithMany()
            .HasForeignKey(o => new { o.CustomerId, o.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(o => o.Reference);

        builder.Property(o => o.CustomerName).HasMaxLength(Customer.FullNameMaxLength).IsRequired();
        builder.Property(o => o.CustomerEmail).HasMaxLength(256);
        builder.Property(o => o.CustomerPhone).HasMaxLength(20);
        builder.Property(o => o.ShippingFullName).HasMaxLength(Customer.FullNameMaxLength).IsRequired();
        builder.Property(o => o.ShippingPhone).HasMaxLength(20).IsRequired();
        builder.Property(o => o.ShippingStreet).HasMaxLength(300).IsRequired();
        builder.Property(o => o.ShippingCity).HasMaxLength(100).IsRequired();
        builder.Property(o => o.ShippingGovernorate).HasMaxLength(50).IsRequired();
        builder.Property(o => o.ShippingPostalCode).HasMaxLength(10);
        builder.Property(o => o.DeliveryMethodName).HasMaxLength(DeliveryMethod.NameMaxLength).IsRequired();
        builder.Property(o => o.DeliveryEstimatedDelay).HasMaxLength(DeliveryMethod.EstimatedDelayMaxLength);
        builder.Property(o => o.CustomerNote).HasMaxLength(Order.NoteMaxLength);
        builder.Property(o => o.CouponCode).HasMaxLength(Coupon.CodeMaxLength);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Orders_Amounts",
                "\"Subtotal\" >= 0 AND \"Discount\" >= 0 AND \"DeliveryFee\" >= 0 AND \"Total\" >= 0");
        });

        // Order numbers are unique PER SHOP (each shop starts at 1001).
        builder.HasIndex(o => new { o.StoreId, o.Number }).IsUnique();
        // The same checkout sent twice gives one order.
        builder.HasIndex(o => new { o.StoreId, o.CustomerId, o.IdempotencyKey }).IsUnique();
        // Customer order history and (Phase 5) the merchant's list by status.
        builder.HasIndex(o => new { o.StoreId, o.CustomerId, o.PlacedAt });
        builder.HasIndex(o => new { o.StoreId, o.Status });
    }
}
