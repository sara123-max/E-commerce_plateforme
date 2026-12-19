using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Notifications;

// The dashboard's bell (D32): the in-app notifications of the SIGNED-IN staff member in the CURRENT shop.
// Every query is filtered by the shop (tenant filter) AND by the recipient: nobody sees or marks another person's notes.

public sealed record NotificationDto(
    int Id, NotificationType Type, string Title, string Body, string? Link, int? OrderNumber, DateTimeOffset CreatedAt, bool IsRead);

public sealed record UnreadNotificationsDto(int Count);

internal static class MyNotifications
{
    public static IQueryable<Domain.Entities.Notification> Of(IApplicationDbContext context, IUser user)
    {
        var userId = user.Id ?? throw new UnauthorizedAccessException();
        return context.Notifications.Where(n => n.Channel == NotificationChannel.InApp && n.RecipientUserId == userId);
    }

    public static ResourceNotFoundException NotFound() => new("Notification introuvable.");
}

/// <summary>My notifications, newest first. <paramref name="UnreadOnly"/>: only the ones not read yet.</summary>
public sealed record GetMyNotificationsQuery(int? Page = null, int? PageSize = null, bool? UnreadOnly = null)
    : IRequest<PagedResult<NotificationDto>>;

public sealed class GetMyNotificationsQueryHandler : IRequestHandler<GetMyNotificationsQuery, PagedResult<NotificationDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;

    public GetMyNotificationsQueryHandler(IApplicationDbContext context, IUser user)
    {
        _context = context;
        _user = user;
    }

    public async Task<PagedResult<NotificationDto>> Handle(GetMyNotificationsQuery request, CancellationToken cancellationToken)
    {
        var query = MyNotifications.Of(_context, _user).AsNoTracking();
        if (request.UnreadOnly == true)
        {
            query = query.Where(n => n.ReadAt == null);
        }

        return await query
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Title, n.Body, n.Link, n.OrderNumber, n.CreatedAt, n.ReadAt != null))
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }
}

public sealed record GetMyUnreadNotificationCountQuery : IRequest<UnreadNotificationsDto>;

public sealed class GetMyUnreadNotificationCountQueryHandler : IRequestHandler<GetMyUnreadNotificationCountQuery, UnreadNotificationsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;

    public GetMyUnreadNotificationCountQueryHandler(IApplicationDbContext context, IUser user)
    {
        _context = context;
        _user = user;
    }

    public async Task<UnreadNotificationsDto> Handle(GetMyUnreadNotificationCountQuery request, CancellationToken cancellationToken) =>
        new(await MyNotifications.Of(_context, _user).CountAsync(n => n.ReadAt == null, cancellationToken));
}

public sealed record MarkNotificationReadCommand(int Id) : IRequest;

public sealed class MarkNotificationReadCommandHandler : IRequestHandler<MarkNotificationReadCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;
    private readonly TimeProvider _time;

    public MarkNotificationReadCommandHandler(IApplicationDbContext context, IUser user, TimeProvider time)
    {
        _context = context;
        _user = user;
        _time = time;
    }

    public async Task Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        // Another person's (or another shop's) notification is "not found".
        var notification = await MyNotifications.Of(_context, _user).FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken)
                           ?? throw MyNotifications.NotFound();

        notification.MarkRead(_time.GetUtcNow());
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public sealed record MarkAllNotificationsReadCommand : IRequest<UnreadNotificationsDto>;

public sealed class MarkAllNotificationsReadCommandHandler : IRequestHandler<MarkAllNotificationsReadCommand, UnreadNotificationsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _user;
    private readonly TimeProvider _time;

    public MarkAllNotificationsReadCommandHandler(IApplicationDbContext context, IUser user, TimeProvider time)
    {
        _context = context;
        _user = user;
        _time = time;
    }

    /// <summary>Returns the number of notifications that were marked read.</summary>
    public async Task<UnreadNotificationsDto> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var unread = await MyNotifications.Of(_context, _user).Where(n => n.ReadAt == null).ToListAsync(cancellationToken);
        var now = _time.GetUtcNow();
        foreach (var notification in unread)
        {
            notification.MarkRead(now);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new UnreadNotificationsDto(unread.Count);
    }
}
