using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(i => i.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The cart and the product are in the SAME shop (composite keys).
        builder.HasOne(i => i.Cart)
            .WithMany(c => c.Items)
            .HasForeignKey(i => new { i.CartId, i.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // A deleted product or variant disappears from the carts.
        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => new { i.ProductId, i.StoreId })
            .HasPrincipalKey(p => new { p.Id, p.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // The variant belongs to the line's product (checked by the cart commands; the product is of the same shop).
        builder.HasOne(i => i.Variant)
            .WithMany()
            .HasForeignKey(i => i.VariantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_CartItems_Quantity", $"\"Quantity\" BETWEEN 1 AND {CartItem.MaxQuantity}"));

        // One line per product / variant in a cart (two indexes: PostgreSQL treats NULL variants as different).
        builder.HasIndex(i => new { i.CartId, i.ProductId }, "IX_CartItems_CartId_ProductId_NoVariant")
            .IsUnique()
            .HasFilter("\"VariantId\" IS NULL");
        builder.HasIndex(i => new { i.CartId, i.ProductId, i.VariantId }, "IX_CartItems_CartId_ProductId_VariantId")
            .IsUnique()
            .HasFilter("\"VariantId\" IS NOT NULL");
    }
}
