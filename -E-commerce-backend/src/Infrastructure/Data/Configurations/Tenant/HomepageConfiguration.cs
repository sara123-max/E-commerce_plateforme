using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

// Home page editor (US-072, D55). Every table is tenant-owned (StoreId, tenant query filter); links between them use
// (Id, StoreId) so a row can only point to a row of the SAME shop, even if a bug sent a wrong id.

public class HomepageSectionConfiguration : IEntityTypeConfiguration<HomepageSection>
{
    public void Configure(EntityTypeBuilder<HomepageSection> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(s => s.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Each section once per shop.
        builder.HasIndex(s => new { s.StoreId, s.Type }).IsUnique();
    }
}

public class HomepageImageConfiguration : IEntityTypeConfiguration<HomepageImage>
{
    public void Configure(EntityTypeBuilder<HomepageImage> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(i => i.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.StorageKey).HasMaxLength(HomepageImage.StorageKeyMaxLength).IsRequired();
        builder.Property(i => i.ThumbnailKey).HasMaxLength(HomepageImage.StorageKeyMaxLength).IsRequired();
        builder.Property(i => i.ContentType).HasMaxLength(50).IsRequired();
        builder.Property(i => i.OriginalFileName).HasMaxLength(HomepageImage.FileNameMaxLength).IsRequired();

        // Clean-up of old unused uploads.
        builder.HasIndex(i => new { i.StoreId, i.Created });

        // A product photo picked for a collage is copied once, then reused.
        builder.HasIndex(i => new { i.StoreId, i.SourceProductImageId });
    }
}

public class HomepageSlideConfiguration : IEntityTypeConfiguration<HomepageSlide>
{
    public void Configure(EntityTypeBuilder<HomepageSlide> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(s => s.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // An image used by a slide cannot be deleted (the code removes the slide first). The 2nd and 3rd images of a
        // collage are optional (null for a single image).
        builder.HasOne(s => s.Image)
            .WithMany()
            .HasForeignKey(s => new { s.ImageId, s.StoreId })
            .HasPrincipalKey(i => new { i.Id, i.StoreId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Image2)
            .WithMany()
            .HasForeignKey(s => new { s.Image2Id, s.StoreId })
            .HasPrincipalKey(i => new { i.Id, i.StoreId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Image3)
            .WithMany()
            .HasForeignKey(s => new { s.Image3Id, s.StoreId })
            .HasPrincipalKey(i => new { i.Id, i.StoreId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(s => s.Title).HasMaxLength(HomepageRules.SlideTitleMaxLength);
        builder.Property(s => s.Text).HasMaxLength(HomepageRules.SlideTextMaxLength);
        builder.Property(s => s.ButtonLabel).HasMaxLength(HomepageRules.ButtonLabelMaxLength);

        // Slides published before the position existed keep the original layout (text on the left).
        builder.Property(s => s.TextPosition).HasDefaultValue(HomepageTextPosition.Left);

        // Slides published before the choice existed keep the centre of their images.
        builder.Property(s => s.ImageFocus).HasDefaultValue(HomepageImageFocus.Center);

        builder.HasIndex(s => new { s.StoreId, s.Position });
    }
}

public class HomepageFeaturedProductConfiguration : IEntityTypeConfiguration<HomepageFeaturedProduct>
{
    public void Configure(EntityTypeBuilder<HomepageFeaturedProduct> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(f => f.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // Deleting a product removes it from the home page.
        builder.HasOne(f => f.Product)
            .WithMany()
            .HasForeignKey(f => new { f.ProductId, f.StoreId })
            .HasPrincipalKey(p => new { p.Id, p.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        // A product is picked once.
        builder.HasIndex(f => new { f.StoreId, f.ProductId }).IsUnique();
    }
}
