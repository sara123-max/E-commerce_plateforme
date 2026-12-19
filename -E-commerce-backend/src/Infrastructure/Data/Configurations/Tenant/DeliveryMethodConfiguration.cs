using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class DeliveryMethodConfiguration : IEntityTypeConfiguration<DeliveryMethod>
{
    public void Configure(EntityTypeBuilder<DeliveryMethod> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(d => d.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(d => d.Name).HasMaxLength(DeliveryMethod.NameMaxLength).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(DeliveryMethod.DescriptionMaxLength);
        builder.Property(d => d.Carrier).HasMaxLength(DeliveryMethod.CarrierMaxLength).IsRequired();
        // The 24 governorate names as a PostgreSQL text[] column.
        builder.Property(d => d.Governorates).IsRequired();
        // Built from MinDays / MaxDays when read; orders keep their own copy.
        builder.Ignore(d => d.EstimatedDelay);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_DeliveryMethods_Fee", "\"Fee\" >= 0");
            t.HasCheckConstraint("CK_DeliveryMethods_FreeShippingThreshold",
                "\"FreeShippingThreshold\" IS NULL OR \"FreeShippingThreshold\" > 0");
            t.HasCheckConstraint("CK_DeliveryMethods_Days",
                "(\"MinDays\" IS NULL AND \"MaxDays\" IS NULL) OR (\"MinDays\" >= 0 AND \"MinDays\" <= \"MaxDays\")");
        });

        // Two methods of the same shop cannot have the same name.
        builder.HasIndex(d => new { d.StoreId, d.Name }).IsUnique();
    }
}
