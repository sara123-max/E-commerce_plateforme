using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(c => c.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Target of the composite foreign key from CustomerAddress (same shop guaranteed by the database).
        builder.HasAlternateKey(c => new { c.Id, c.StoreId });

        builder.Property(c => c.FullName).HasMaxLength(Customer.FullNameMaxLength).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(20);
        builder.Property(c => c.BlockedReason).HasMaxLength(Customer.BlockedReasonMaxLength);
        builder.Property(c => c.InternalNotes).HasMaxLength(2000);

        // Unique PER SHOP (decision D13): the same email can be a customer of two different shops.
        builder.HasIndex(c => new { c.StoreId, c.UserId }).IsUnique();
        builder.HasIndex(c => new { c.StoreId, c.Email }).IsUnique().HasFilter("\"Email\" IS NOT NULL");
        builder.HasIndex(c => new { c.StoreId, c.Phone }).IsUnique().HasFilter("\"Phone\" IS NOT NULL");
    }
}
