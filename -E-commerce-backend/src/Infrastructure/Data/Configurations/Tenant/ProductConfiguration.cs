using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(p => p.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasAlternateKey(p => new { p.Id, p.StoreId });

        // Category of the SAME shop; a category used by products cannot be deleted.
        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => new { p.CategoryId, p.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(p => p.Sku).HasMaxLength(Product.SkuMaxLength).IsRequired();
        builder.Property(p => p.ShortDescription).HasMaxLength(Product.ShortDescriptionMaxLength);
        builder.Property(p => p.Description).HasMaxLength(Product.DescriptionMaxLength);

        builder.Ignore(p => p.CurrentStockLevel);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Products_Price", "\"Price\" > 0");
            t.HasCheckConstraint("CK_Products_PromoPrice", "\"PromoPrice\" IS NULL OR (\"PromoPrice\" > 0 AND \"PromoPrice\" <= \"Price\")");
            t.HasCheckConstraint("CK_Products_CostPrice", "\"CostPrice\" IS NULL OR \"CostPrice\" >= 0");
            // Last line of defence of the stock rules (the stock service checks first).
            t.HasCheckConstraint("CK_Products_StockQuantity", "\"StockQuantity\" >= 0");
            t.HasCheckConstraint("CK_Products_LowStockThreshold", "\"LowStockThreshold\" >= 0");
        });

        // SKU unique PER SHOP (US-015); two shops may use the same SKU.
        builder.HasIndex(p => new { p.StoreId, p.Sku }).IsUnique();
        builder.HasIndex(p => new { p.StoreId, p.CategoryId });
        builder.HasIndex(p => new { p.StoreId, p.Status });
    }
}
