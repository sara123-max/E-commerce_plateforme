using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(c => c.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Target of composite foreign keys (same shop guaranteed by the database).
        builder.HasAlternateKey(c => new { c.Id, c.StoreId });

        // The parent is a category of the SAME shop. A category with sub-categories cannot be deleted.
        builder.HasOne(c => c.Parent)
            .WithMany(c => c.Children)
            .HasForeignKey(c => new { c.ParentId, c.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(c => c.Name).HasMaxLength(Category.NameMaxLength).IsRequired();

        builder.HasIndex(c => new { c.StoreId, c.ParentId });
    }
}
