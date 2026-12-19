using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");

        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(h => h.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(h => h.Order)
            .WithMany(o => o.StatusHistory)
            .HasForeignKey(h => new { h.OrderId, h.StoreId })
            .HasPrincipalKey(o => new { o.Id, o.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(h => h.ChangedByUserId).HasMaxLength(450);
        builder.Property(h => h.Note).HasMaxLength(OrderStatusHistory.NoteMaxLength);

        builder.HasIndex(h => new { h.OrderId, h.ChangedAt });
    }
}
