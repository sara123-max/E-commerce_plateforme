using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(m => m.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // History of a product of the SAME shop; removed with the product.
        builder.HasOne(m => m.Product)
            .WithMany()
            .HasForeignKey(m => new { m.ProductId, m.StoreId })
            .HasPrincipalKey(p => new { p.Id, p.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // A deleted variant keeps its history: the link is cleared, VariantLabel stays.
        builder.HasOne(m => m.Variant)
            .WithMany()
            .HasForeignKey(m => m.VariantId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(m => m.VariantLabel).HasMaxLength(StockMovement.VariantLabelMaxLength);
        builder.Property(m => m.Reason).HasMaxLength(StockMovement.ReasonMaxLength);
        builder.Property(m => m.Reference).HasMaxLength(StockMovement.ReferenceMaxLength);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_StockMovements_Quantity", "\"Quantity\" <> 0");
            t.HasCheckConstraint("CK_StockMovements_StockAfter", "\"StockAfter\" >= 0");
        });

        builder.HasIndex(m => new { m.ProductId, m.Created });
        builder.HasIndex(m => new { m.StoreId, m.Created });
    }
}
