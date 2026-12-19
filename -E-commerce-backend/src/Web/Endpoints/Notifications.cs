using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Notifications;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The dashboard's bell (D32): the in-app notifications of the signed-in staff member in the current shop.
/// No permission is needed: each person only ever sees, and marks, their own notifications.
/// </summary>
public class Notifications : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/notifications";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetMyNotifications);
        groupBuilder.MapGet(GetMyUnreadNotificationCount, "unread-count");
        groupBuilder.MapPost(MarkNotificationRead, "{id:int}/read");
        groupBuilder.MapPost(MarkAllNotificationsRead, "read-all");
    }

    [EndpointSummary("My notifications")]
    [EndpointDescription("Newest first. unreadOnly=true: only the unread ones. page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<NotificationDto>>> GetMyNotifications(
        [AsParameters] GetMyNotificationsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Number of unread notifications")]
    public static async Task<Ok<UnreadNotificationsDto>> GetMyUnreadNotificationCount(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyUnreadNotificationCountQuery(), cancellationToken));

    [EndpointSummary("Mark a notification as read")]
    [EndpointDescription("404 if it is not one of my notifications in this shop.")]
    public static async Task<NoContent> MarkNotificationRead(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new MarkNotificationReadCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Mark all my notifications as read")]
    [EndpointDescription("Returns how many were marked.")]
    public static async Task<Ok<UnreadNotificationsDto>> MarkAllNotificationsRead(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new MarkAllNotificationsReadCommand(), cancellationToken));
}
