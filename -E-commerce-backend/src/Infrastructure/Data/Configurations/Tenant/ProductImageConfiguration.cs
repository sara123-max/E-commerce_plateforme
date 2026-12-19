using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(i => i.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.Product)
            .WithMany(p => p.Images)
            .HasForeignKey(i => new { i.ProductId, i.StoreId })
            .HasPrincipalKey(p => new { p.Id, p.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(i => i.StorageKey).HasMaxLength(ProductImage.StorageKeyMaxLength).IsRequired();
        builder.Property(i => i.ThumbnailKey).HasMaxLength(ProductImage.StorageKeyMaxLength).IsRequired();
        builder.Property(i => i.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(i => i.OriginalFileName).HasMaxLength(ProductImage.FileNameMaxLength).IsRequired();

        builder.HasIndex(i => i.ProductId);

        // At most one primary image per product (US-018).
        builder.HasIndex(i => i.ProductId, "IX_ProductImages_ProductId_Primary")
            .IsUnique()
            .HasFilter("\"IsPrimary\" = TRUE");
    }
}
