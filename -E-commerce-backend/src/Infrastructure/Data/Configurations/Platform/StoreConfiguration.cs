using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();

        builder.Property(s => s.Subdomain).HasMaxLength(Store.SubdomainMaxLength).IsRequired();
        // Platform-level uniqueness: one subdomain = one shop.
        builder.HasIndex(s => s.Subdomain).IsUnique();

        builder.Property(s => s.LogoUrl).HasMaxLength(500);
        builder.Property(s => s.FaviconUrl).HasMaxLength(500);
        builder.Property(s => s.Description).HasMaxLength(2000);
        builder.Property(s => s.Address).HasMaxLength(500);
        builder.Property(s => s.Phone).HasMaxLength(30);
        builder.Property(s => s.Email).HasMaxLength(256);
        builder.Property(s => s.Currency).HasMaxLength(3).IsRequired();
        builder.Property(s => s.Language).HasMaxLength(10).IsRequired();
        builder.Property(s => s.TimeZone).HasMaxLength(64).IsRequired();

        builder.HasIndex(s => s.Status);

        // Current suspension (D40). No foreign key on the admin's id: like the audit log, it survives the account.
        builder.Property(s => s.SuspendedByUserId).HasMaxLength(450);
        builder.Property(s => s.SuspensionReason).HasMaxLength(Store.SuspensionReasonMaxLength);
    }
}
