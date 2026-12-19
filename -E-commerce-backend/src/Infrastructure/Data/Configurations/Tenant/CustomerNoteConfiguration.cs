using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class CustomerNoteConfiguration : IEntityTypeConfiguration<CustomerNote>
{
    public void Configure(EntityTypeBuilder<CustomerNote> builder)
    {
        builder.HasOne<Store>()
            .WithMany()
            .HasForeignKey(n => n.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The customer of the SAME shop; the notes go with the customer.
        builder.HasOne(n => n.Customer)
            .WithMany(c => c.Notes)
            .HasForeignKey(n => new { n.CustomerId, n.StoreId })
            .HasPrincipalKey(c => new { c.Id, c.StoreId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(n => n.AuthorUserId).HasMaxLength(450).IsRequired();
        builder.Property(n => n.AuthorName).HasMaxLength(CustomerNote.AuthorNameMaxLength).IsRequired();
        builder.Property(n => n.Text).HasMaxLength(CustomerNote.TextMaxLength).IsRequired();

        builder.HasIndex(n => new { n.StoreId, n.CustomerId, n.CreatedAt });
    }
}
