using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

public class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.HasOne(s => s.Store)
            .WithMany(st => st.Subscriptions)
            .HasForeignKey(s => s.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Plan)
            .WithMany()
            .HasForeignKey(s => s.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.ConfirmedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(s => s.PaymentNote).HasMaxLength(Subscription.PaymentNoteMaxLength);

        // Copies taken when requested (D42) and authors of the requests (no foreign key: they survive the account).
        builder.Property(s => s.PlanName).HasMaxLength(Plan.NameMaxLength);
        builder.Property(s => s.RequestedByUserId).HasMaxLength(450);
        builder.Property(s => s.CancellationRequestedByUserId).HasMaxLength(450);

        builder.HasIndex(s => new { s.StoreId, s.Status });

        // D41: at most one request waiting for its payment per shop — a second simultaneous request fails here.
        builder.HasIndex(s => s.StoreId, "IX_Subscriptions_StoreId_OnePending")
            .IsUnique()
            .HasFilter("\"Status\" = 'Pending'");

        // D46: one free trial per shop, ever (the trial is the only row without a plan).
        builder.HasIndex(s => s.StoreId, "IX_Subscriptions_StoreId_OneTrial")
            .IsUnique()
            .HasFilter("\"PlanId\" IS NULL");
    }
}
