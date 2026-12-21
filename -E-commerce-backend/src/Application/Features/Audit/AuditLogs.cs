using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Audit;

// Reading the audit log (US-064…067, D49). AuditLog is a platform table (it also holds platform events with no shop),
// so it has no tenant filter: the shop reader restricts EXPLICITLY to the current shop; only the Super Admin path reads
// every line. Audit rows are never changed (interceptor + database trigger).

/// <summary>
/// One audit line. <see cref="OldValues"/> / <see cref="NewValues"/>: JSON text of the changed fields (never secrets).
/// <see cref="StoreId"/> null = a platform event (sign-up step, failed login without shop, plan change...).
/// </summary>
public sealed record AuditLogDto(
    int Id,
    DateTimeOffset Timestamp,
    string Action,
    string? UserId,
    string? UserName,
    int? StoreId,
    string? StoreName,
    string? EntityType,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress);

public interface IAuditLogFilter
{
    int? Page { get; }
    int? PageSize { get; }

    /// <summary>Exact action ("Order.StatusChanged") or a family ending with a dot ("Auth.").</summary>
    string? Action { get; }
    string? EntityType { get; }
    string? EntityId { get; }
    string? UserId { get; }
    DateTimeOffset? From { get; }
    DateTimeOffset? To { get; }
}

/// <summary>The CURRENT shop's audit log (audit.read: Owner, Administrateur), newest first.</summary>
public sealed record GetShopAuditLogsQuery(
    int? Page = null,
    int? PageSize = null,
    string? Action = null,
    string? EntityType = null,
    string? EntityId = null,
    string? UserId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null) : IRequest<PagedResult<AuditLogDto>>, IAuditLogFilter;

/// <summary>
/// The whole audit log (Super Admin, platform.audit.read). <paramref name="StoreId"/>: one shop;
/// <paramref name="PlatformOnly"/>: only the events without a shop.
/// </summary>
public sealed record GetPlatformAuditLogsQuery(
    int? Page = null,
    int? PageSize = null,
    string? Action = null,
    string? EntityType = null,
    string? EntityId = null,
    string? UserId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int? StoreId = null,
    bool? PlatformOnly = null) : IRequest<PagedResult<AuditLogDto>>, IAuditLogFilter;

public abstract class AuditLogFilterValidator<T> : AbstractValidator<T>
    where T : IAuditLogFilter
{
    protected AuditLogFilterValidator()
    {
        RuleFor(q => q.Action).MaximumLength(100).OverridePropertyName("action");
        RuleFor(q => q.EntityType).MaximumLength(100).OverridePropertyName("entityType");
        RuleFor(q => q.EntityId).MaximumLength(100).OverridePropertyName("entityId");
        RuleFor(q => q.UserId).MaximumLength(450).OverridePropertyName("userId");
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From).When(q => q.From is not null && q.To is not null)
            .WithMessage("La date de fin doit être après la date de début.").OverridePropertyName("to");
    }
}

public sealed class GetShopAuditLogsQueryValidator : AuditLogFilterValidator<GetShopAuditLogsQuery>;

public sealed class GetPlatformAuditLogsQueryValidator : AuditLogFilterValidator<GetPlatformAuditLogsQuery>;

internal static class AuditLogQueries
{
    public static IQueryable<AuditLog> Filter(IQueryable<AuditLog> query, IAuditLogFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var action = filter.Action.Trim();
            query = action.EndsWith('.')
                ? query.Where(a => a.Action.StartsWith(action))
                : query.Where(a => a.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            query = query.Where(a => a.EntityType == filter.EntityType.Trim());
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            query = query.Where(a => a.EntityId == filter.EntityId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(filter.UserId))
        {
            query = query.Where(a => a.UserId == filter.UserId);
        }

        if (filter.From is { } from)
        {
            query = query.Where(a => a.Timestamp >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(a => a.Timestamp <= to);
        }

        return query;
    }

    public static Task<PagedResult<AuditLogDto>> PageAsync(
        IApplicationDbContext context, IQueryable<AuditLog> query, IAuditLogFilter filter, CancellationToken cancellationToken) =>
        query
            .OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.Id)
            .Select(a => new AuditLogDto(
                a.Id, a.Timestamp, a.Action, a.UserId, a.UserName, a.StoreId,
                context.Stores.Where(s => s.Id == a.StoreId).Select(s => s.Name).FirstOrDefault(),
                a.EntityType, a.EntityId, a.OldValues, a.NewValues, a.IpAddress))
            .ToPagedResultAsync(filter.Page, filter.PageSize, cancellationToken);
}

public sealed class AuditLogQueryHandlers :
    IRequestHandler<GetShopAuditLogsQuery, PagedResult<AuditLogDto>>,
    IRequestHandler<GetPlatformAuditLogsQuery, PagedResult<AuditLogDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;

    public AuditLogQueryHandlers(IApplicationDbContext context, ITenantContext tenant)
    {
        _context = context;
        _tenant = tenant;
    }

    public Task<PagedResult<AuditLogDto>> Handle(GetShopAuditLogsQuery request, CancellationToken cancellationToken)
    {
        // Explicit: this shop's lines only, including the Super Admin's support-access lines about it (D19, D49).
        var storeId = _tenant.RequiredStoreId;
        var query = _context.AuditLogs.AsNoTracking().Where(a => a.StoreId == storeId);
        return AuditLogQueries.PageAsync(_context, AuditLogQueries.Filter(query, request), request, cancellationToken);
    }

    public Task<PagedResult<AuditLogDto>> Handle(GetPlatformAuditLogsQuery request, CancellationToken cancellationToken)
    {
        // Super Admin path (platform permission checked by the endpoint): every line.
        var query = _context.AuditLogs.AsNoTracking();
        if (request.PlatformOnly == true)
        {
            query = query.Where(a => a.StoreId == null);
        }
        else if (request.StoreId is { } storeId)
        {
            query = query.Where(a => a.StoreId == storeId);
        }

        return AuditLogQueries.PageAsync(_context, AuditLogQueries.Filter(query, request), request, cancellationToken);
    }
}
