using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CleanArchitecture.Infrastructure.Data.Interceptors;

/// <summary>
/// Automatic audit of the main business records (US-065, US-066, D49), in the SAME save (and so the same transaction)
/// as the change itself:
/// - a change ("Data.Updated"): only the changed fields, with their old and new values;
/// - a deletion ("Data.Deleted"): a copy of the deleted record's fields.
/// Never recorded: passwords, hashes, codes, tokens and stamps (any field whose name contains them), the technical audit
/// columns, and counters that have their own ledger (stock quantities = stock movements, coupon uses = orders).
/// Creations are not repeated here: every record keeps its own Created / CreatedBy columns.
/// Orders are not in the list: their lifecycle is OrderStatusHistory and the explicit "Order.*" audit lines (US-067).
/// Also refuses any change or deletion of an existing audit row: the log can only grow (D49).
/// </summary>
public sealed class AuditChangesInterceptor : SaveChangesInterceptor
{
    /// <summary>The audited business records (D49). Plans have their own complete audit lines (Plan.*).</summary>
    private static readonly HashSet<Type> Audited =
    [
        typeof(Store), typeof(StoreMember),
        typeof(Category), typeof(Product), typeof(ProductVariant), typeof(ProductImage),
        typeof(DeliveryMethod), typeof(Coupon),
        typeof(Customer), typeof(CustomerAddress),
    ];

    private static readonly HashSet<string> IgnoredProperties = new(StringComparer.Ordinal)
    {
        nameof(BaseAuditableEntity.Created), nameof(BaseAuditableEntity.CreatedBy),
        nameof(BaseAuditableEntity.LastModified), nameof(BaseAuditableEntity.LastModifiedBy),
        // Their own ledgers: stock movements (D20) and orders (coupon uses, D35).
        "StockQuantity", "UsedCount",
    };

    private static readonly string[] SensitiveFragments = ["password", "hash", "token", "secret", "stamp", "otp"];

    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IUser _user;
    private readonly IClientInfo _client;
    private readonly TimeProvider _time;

    public AuditChangesInterceptor(IUser user, IClientInfo client, TimeProvider time)
    {
        _user = user;
        _client = client;
        _time = time;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Audit(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Audit(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public static bool IsSensitive(string propertyName) =>
        SensitiveFragments.Any(f => propertyName.Contains(f, StringComparison.OrdinalIgnoreCase));

    private void Audit(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();

        if (context.ChangeTracker.Entries<AuditLog>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit log rows cannot be changed or deleted (D49).");
        }

        var lines = new List<AuditLog>();
        var now = _time.GetUtcNow();

        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(e => e.State is EntityState.Modified or EntityState.Deleted && Audited.Contains(e.Entity.GetType()))
                     .ToList())
        {
            var properties = entry.Properties
                .Where(p => !p.Metadata.IsPrimaryKey() && !IgnoredProperties.Contains(p.Metadata.Name) && !IsSensitive(p.Metadata.Name))
                .ToList();

            string? oldValues;
            string? newValues;
            string action;

            if (entry.State == EntityState.Modified)
            {
                var changed = properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList();
                if (changed.Count == 0)
                {
                    continue;
                }

                action = AuditActions.DataUpdated;
                oldValues = Serialize(changed, p => p.OriginalValue);
                newValues = Serialize(changed, p => p.CurrentValue);
            }
            else
            {
                action = AuditActions.DataDeleted;
                oldValues = Serialize(properties, p => p.OriginalValue);
                newValues = null;
            }

            lines.Add(new AuditLog(
                StoreOf(entry), _user.Id, userName: null, action, entry.Metadata.ClrType.Name, KeyOf(entry),
                oldValues, newValues, _client.IpAddress, now));
        }

        if (lines.Count > 0)
        {
            context.Set<AuditLog>().AddRange(lines);
        }
    }

    private static int? StoreOf(EntityEntry entry) => entry.Entity switch
    {
        ITenantOwned owned => owned.StoreId,
        Store store => store.Id,
        _ => null,
    };

    private static string KeyOf(EntityEntry entry) => string.Join(
        ",",
        entry.Properties.Where(p => p.Metadata.IsPrimaryKey())
            .Select(p => Convert.ToString(p.OriginalValue ?? p.CurrentValue, CultureInfo.InvariantCulture)));

    private static string Serialize(IEnumerable<PropertyEntry> properties, Func<PropertyEntry, object?> value) =>
        JsonSerializer.Serialize(properties.ToDictionary(p => p.Metadata.Name, value), Json);
}
