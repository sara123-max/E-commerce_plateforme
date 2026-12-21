using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

/// <summary>Storefront visits (D51). The unique index is the target of the SQL upsert in <c>VisitRecorder</c>.</summary>
public class StoreVisitConfiguration : IEntityTypeConfiguration<StoreVisit>
{
    public void Configure(EntityTypeBuilder<StoreVisit> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(v => v.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // One row per visitor and shop day.
        builder.HasIndex(v => new { v.StoreId, v.Day, v.VisitorId }).IsUnique();

        // "Visitors right now".
        builder.HasIndex(v => new { v.StoreId, v.LastSeenAt });
    }
}

/// <summary>Product page views (D51): unique per product, visitor and shop day; deleted with the product.</summary>
public class ProductViewConfiguration : IEntityTypeConfiguration<ProductView>
{
    public void Configure(EntityTypeBuilder<ProductView> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(v => v.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(v => v.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(v => new { v.StoreId, v.ProductId, v.Day, v.VisitorId }).IsUnique();

        // "Most viewed products" of a period.
        builder.HasIndex(v => new { v.StoreId, v.Day });
    }
}
