using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    // Kind is stored as text (enum convention in ApplicationDbContext).
    private const string NotCustomer = "\"Kind\" <> 'Customer'";

    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(ApplicationUser.FullNameMaxLength).IsRequired();
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);

        builder.HasIndex(u => u.Kind);

        // Staff and platform admin accounts: email and phone are unique across the whole platform.
        // Customer accounts are excluded: they are unique per shop (see CustomerConfiguration).
        builder.HasIndex(u => u.NormalizedEmail, "IX_AspNetUsers_NormalizedEmail_NonCustomer")
            .IsUnique()
            .HasFilter($"{NotCustomer} AND \"NormalizedEmail\" IS NOT NULL");

        builder.HasIndex(u => u.PhoneNumber, "IX_AspNetUsers_PhoneNumber_NonCustomer")
            .IsUnique()
            .HasFilter($"{NotCustomer} AND \"PhoneNumber\" IS NOT NULL");
    }
}
