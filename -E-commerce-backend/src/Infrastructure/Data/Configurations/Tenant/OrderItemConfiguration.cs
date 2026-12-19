using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(i => i.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Lines of an order of the SAME shop.
        builder.HasOne(i => i.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(i => new { i.OrderId, i.StoreId })
            .HasPrincipalKey(o => new { o.Id, o.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // The line keeps its copy (name, price…) if the product or variant is deleted later: the link is cleared.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<ProductVariant>()
            .WithMany()
            .HasForeignKey(i => i.VariantId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(i => i.ProductName).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(i => i.VariantLabel).HasMaxLength(OrderItem.VariantLabelMaxLength);
        builder.Property(i => i.Sku).HasMaxLength(Product.SkuMaxLength).IsRequired();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_OrderItems_UnitPrice", "\"UnitPrice\" > 0");
        });

        // Units in Pending orders per product / variant (D22).
        builder.HasIndex(i => new { i.StoreId, i.ProductId, i.VariantId });
    }
}
