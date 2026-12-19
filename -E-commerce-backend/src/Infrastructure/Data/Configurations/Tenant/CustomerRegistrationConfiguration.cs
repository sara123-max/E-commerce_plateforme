using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CustomerRegistrationConfiguration : IEntityTypeConfiguration<CustomerRegistration>
{
    public void Configure(EntityTypeBuilder<CustomerRegistration> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(r => r.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.PublicId).IsUnique();

        builder.Property(r => r.FullName).HasMaxLength(Customer.FullNameMaxLength).IsRequired();
        builder.Property(r => r.Email).HasMaxLength(256);
        builder.Property(r => r.Phone).HasMaxLength(20);
        builder.Property(r => r.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(r => r.CodeHash).HasMaxLength(64);

        // At most one OPEN sign-up per email / phone IN EACH SHOP (D13: the same email may be a customer of
        // two shops). Also settles two simultaneous sign-up requests.
        builder.HasIndex(r => new { r.StoreId, r.Email }, "IX_CustomerRegistrations_StoreId_Email_Open")
            .IsUnique()
            .HasFilter("\"CompletedAt\" IS NULL AND \"Email\" IS NOT NULL");

        builder.HasIndex(r => new { r.StoreId, r.Phone }, "IX_CustomerRegistrations_StoreId_Phone_Open")
            .IsUnique()
            .HasFilter("\"CompletedAt\" IS NULL AND \"Phone\" IS NOT NULL");

        // For a future clean-up job of abandoned sign-ups.
        builder.HasIndex(r => r.ExpiresAt);
    }
}
