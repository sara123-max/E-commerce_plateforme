using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PendingRegistrationConfiguration : IEntityTypeConfiguration<PendingRegistration>
{
    public void Configure(EntityTypeBuilder<PendingRegistration> builder)
    {
        builder.HasIndex(r => r.PublicId).IsUnique();

        builder.Property(r => r.Email).HasMaxLength(256);
        builder.Property(r => r.Phone).HasMaxLength(20);
        builder.Property(r => r.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(r => r.CodeHash).HasMaxLength(64);
        builder.Property(r => r.TicketHash).HasMaxLength(64);

        // At most one OPEN sign-up per email / phone (also settles simultaneous step-1 requests).
        builder.HasIndex(r => r.Email, "IX_PendingRegistrations_Email_Open")
            .IsUnique()
            .HasFilter("\"CompletedAt\" IS NULL AND \"Email\" IS NOT NULL");

        builder.HasIndex(r => r.Phone, "IX_PendingRegistrations_Phone_Open")
            .IsUnique()
            .HasFilter("\"CompletedAt\" IS NULL AND \"Phone\" IS NOT NULL");

        // For a future clean-up job of abandoned sign-ups.
        builder.HasIndex(r => r.ExpiresAt);
    }
}
