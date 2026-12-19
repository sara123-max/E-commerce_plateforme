using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(c => c.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The customer of the SAME shop; the cart goes with the customer.
        builder.HasOne(c => c.Customer)
            .WithMany()
            .HasForeignKey(c => new { c.CustomerId, c.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // One cart per customer.
        builder.HasIndex(c => new { c.StoreId, c.CustomerId }).IsUnique();
    }
}
