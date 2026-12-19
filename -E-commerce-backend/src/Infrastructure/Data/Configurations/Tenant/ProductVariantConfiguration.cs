using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(v => v.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The product is in the SAME shop; deleting a product deletes its variants.
        builder.HasOne(v => v.Product)
            .WithMany(p => p.Variants)
            .HasForeignKey(v => new { v.ProductId, v.StoreId })
            .HasPrincipalKey(p => new { p.Id, p.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(v => v.Size).HasMaxLength(ProductVariant.OptionMaxLength);
        builder.Property(v => v.Color).HasMaxLength(ProductVariant.OptionMaxLength);
        builder.Property(v => v.Material).HasMaxLength(ProductVariant.OptionMaxLength);
        builder.Property(v => v.Sku).HasMaxLength(Product.SkuMaxLength).IsRequired();

        builder.Ignore(v => v.Label);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ProductVariants_Price", "\"Price\" IS NULL OR \"Price\" > 0");
            t.HasCheckConstraint("CK_ProductVariants_StockQuantity", "\"StockQuantity\" >= 0");
        });

        builder.HasIndex(v => new { v.StoreId, v.Sku }).IsUnique();
    }
}
