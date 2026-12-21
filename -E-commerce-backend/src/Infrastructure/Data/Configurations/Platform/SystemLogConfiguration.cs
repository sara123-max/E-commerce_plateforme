using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Data.Configurations;

/// <summary>System logs (US-063, D48): a platform table, no foreign key (a log line must survive its shop).</summary>
public class SystemLogConfiguration : IEntityTypeConfiguration<SystemLog>
{
    public void Configure(EntityTypeBuilder<SystemLog> builder)
    {
        builder.Property(l => l.Level).HasMaxLength(SystemLog.LevelMaxLength).IsRequired();
        builder.Property(l => l.Category).HasMaxLength(SystemLog.CategoryMaxLength).IsRequired();
        builder.Property(l => l.Message).HasMaxLength(SystemLog.MessageMaxLength).IsRequired();
        builder.Property(l => l.Exception).HasMaxLength(SystemLog.ExceptionMaxLength);
        builder.Property(l => l.RequestPath).HasMaxLength(SystemLog.RequestPathMaxLength);

        builder.HasIndex(l => l.Timestamp);
        builder.HasIndex(l => new { l.StoreId, l.Timestamp });
        builder.HasIndex(l => new { l.Severity, l.Timestamp });
    }
}
