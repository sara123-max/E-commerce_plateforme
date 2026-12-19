using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class OrderCommentConfiguration : IEntityTypeConfiguration<OrderComment>
{
    public void Configure(EntityTypeBuilder<OrderComment> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(c => c.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The order of the SAME shop; the comments go with the order.
        builder.HasOne(c => c.Order)
            .WithMany(o => o.Comments)
            .HasForeignKey(c => new { c.OrderId, c.StoreId })
            .HasPrincipalKey(o => new { o.Id, o.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(c => c.AuthorUserId).HasMaxLength(450).IsRequired();
        builder.Property(c => c.AuthorName).HasMaxLength(OrderComment.AuthorNameMaxLength).IsRequired();
        builder.Property(c => c.Text).HasMaxLength(OrderComment.TextMaxLength).IsRequired();

        builder.HasIndex(c => new { c.StoreId, c.OrderId, c.CreatedAt });
    }
}
