using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Team management of the current shop (US-010…012, D52, D53): the team page and staff invitations.
/// Requires "members.manage" in THAT shop (Owner, Administrateur). The shop always comes from the server-side tenant
/// context; the finer rules (Administrator limited, Owner protected) are checked by the handlers.
/// </summary>
public class StoreTeam : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/store/team";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetTeam).RequirePermission(Permissions.MembersManage);
        groupBuilder.MapPost(InviteStaff, "invitations").RequirePermission(Permissions.MembersManage);
        groupBuilder.MapPost(ResendInvitation, "invitations/{id:int}/resend").RequirePermission(Permissions.MembersManage);
        groupBuilder.MapDelete(RevokeInvitation, "invitations/{id:int}").RequirePermission(Permissions.MembersManage);
    }

    public sealed record InviteRequest(string Contact, StoreRole Role);

    [EndpointSummary("Team")]
    [EndpointDescription("Seats (used / limit / available), members with their status, and invitations waiting for an answer.")]
    public static async Task<Ok<TeamDto>> GetTeam(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetTeamQuery(), cancellationToken));

    [EndpointSummary("Invite a staff member")]
    [EndpointDescription("Email or phone + role. Sends a single-use link valid 7 days. 409 when the person is already in the team or already invited; 400 when no seat is left; 503 when the message could not be sent (nothing is saved).")]
    public static async Task<Created<TeamInvitationDto>> InviteStaff(ISender sender, InviteRequest request, CancellationToken cancellationToken)
    {
        var invitation = await sender.Send(new InviteStaffCommand(request.Contact, request.Role), cancellationToken);
        return TypedResults.Created($"/api/v1/store/team/invitations/{invitation.Id}", invitation);
    }

    [EndpointSummary("Resend an invitation")]
    [EndpointDescription("New link (the previous one stops working), valid 7 more days. 1 minute between sends, 5 sends at most.")]
    public static async Task<Ok<TeamInvitationDto>> ResendInvitation(ISender sender, int id, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new ResendInvitationCommand(id), cancellationToken));

    [EndpointSummary("Revoke an invitation")]
    [EndpointDescription("The link stops working at once and the seat is freed.")]
    public static async Task<NoContent> RevokeInvitation(ISender sender, int id, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeInvitationCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
