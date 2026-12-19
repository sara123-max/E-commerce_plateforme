using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(a => a.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Composite key (CustomerId, StoreId): an address can never point to a customer of another shop.
        builder.HasOne(a => a.Customer)
            .WithMany(c => c.Addresses)
            .HasForeignKey(a => new { a.CustomerId, a.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(a => a.Label).HasMaxLength(50);
        builder.Property(a => a.FullName).HasMaxLength(Customer.FullNameMaxLength).IsRequired();
        builder.Property(a => a.Phone).HasMaxLength(20).IsRequired();
        builder.Property(a => a.Street).HasMaxLength(300).IsRequired();
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Governorate).HasMaxLength(50).IsRequired();
        builder.Property(a => a.PostalCode).HasMaxLength(10);

        // At most one default address per customer.
        builder.HasIndex(a => a.CustomerId, "IX_CustomerAddresses_CustomerId_Default")
            .IsUnique()
            .HasFilter("\"IsDefault\" = TRUE");
    }
}
