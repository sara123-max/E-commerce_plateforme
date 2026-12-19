using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.Property(p => p.Name).HasMaxLength(Plan.NameMaxLength).IsRequired();
        builder.HasIndex(p => p.Name).IsUnique();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Plans_Prices_NonNegative", "\"MonthlyPrice\" >= 0 AND \"YearlyPrice\" >= 0");
            // Null = unlimited; a finite limit is at least 1 (D42, never a fake "huge" number).
            t.HasCheckConstraint(
                "CK_Plans_Limits_Positive",
                "(\"MaxProducts\" IS NULL OR \"MaxProducts\" > 0) AND (\"MaxUsers\" IS NULL OR \"MaxUsers\" > 0)");
        });
    }
}
