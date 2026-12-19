using System.Text.Json;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Common.Auditing;

/// <summary>
/// One line of the audit log. Never put passwords, codes, tokens or request bodies in it.
/// </summary>
public sealed record AuditEntry(
    string Action,
    string? UserId,
    string? UserName,
    string? IpAddress,
    int? StoreId = null,
    string? EntityType = null,
    string? EntityId = null,
    string? NewValues = null,
    string? OldValues = null);

/// <summary>
/// Writes audit log lines (US-064..067, brief §11). AuditLog is a platform table: StoreId is set explicitly.
/// When an entry has no IP address, the caller's IP address is used.
/// </summary>
public sealed class AuditTrail
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;
    private readonly IClientInfo _client;

    public AuditTrail(IApplicationDbContext context, TimeProvider timeProvider, IClientInfo client)
    {
        _context = context;
        _timeProvider = timeProvider;
        _client = client;
    }

    /// <summary>Small JSON details for <see cref="AuditEntry.NewValues"/> (never secrets).</summary>
    public static string Details(object values) => JsonSerializer.Serialize(values);

    /// <summary>
    /// Adds the line WITHOUT saving: it is saved by the caller's next SaveChanges, so it is kept only
    /// if the operation itself is saved (same transaction).
    /// </summary>
    public void Add(AuditEntry entry) =>
        _context.AuditLogs.Add(new AuditLog(
            entry.StoreId, entry.UserId, entry.UserName, entry.Action, entry.EntityType, entry.EntityId,
            entry.OldValues, entry.NewValues, entry.IpAddress ?? _client.IpAddress, _timeProvider.GetUtcNow()));

    /// <summary>
    /// Saves the line immediately (its own SaveChanges), e.g. for a failure that is followed by an error.
    /// Call it when no other change is pending in the request, otherwise that change would be saved with it.
    /// </summary>
    public async Task WriteNowAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        Add(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
