using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>Staff of the current shop. Requires the "members.manage" permission in THAT shop (Owner, Administrateur).</summary>
public class StoreMembers : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/store/members";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetStoreMembers).RequirePermission(Permissions.MembersManage);
        groupBuilder.MapPost(DisableMember, "{userId}/disable").RequirePermission(Permissions.MembersManage);
        groupBuilder.MapPost(EnableMember, "{userId}/enable").RequirePermission(Permissions.MembersManage);
        groupBuilder.MapDelete(RemoveMember, "{userId}").RequirePermission(Permissions.MembersManage);
    }

    [EndpointSummary("Shop staff")]
    [EndpointDescription("Members of the current shop with their role and status (permission members.manage).")]
    public static async Task<Ok<IReadOnlyList<StoreMemberDto>>> GetStoreMembers(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStoreMembersQuery(), cancellationToken));

    [EndpointSummary("Disable a member")]
    [EndpointDescription("Immediate: the member loses access to this shop at the next request. Frees a seat. Owner protected; an Administrator manages only the roles below Administrator; nobody disables themselves.")]
    public static async Task<NoContent> DisableMember(ISender sender, string userId, CancellationToken cancellationToken)
    {
        await sender.Send(new ManageMemberCommand(userId, MemberAction.Disable), cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Re-enable a member")]
    [EndpointDescription("Gives back access to a disabled member if a seat is free (plan user limit).")]
    public static async Task<NoContent> EnableMember(ISender sender, string userId, CancellationToken cancellationToken)
    {
        await sender.Send(new ManageMemberCommand(userId, MemberAction.Enable), cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Remove a member")]
    [EndpointDescription("Removes the membership in this shop only: the person's account is kept (it may belong to other shops).")]
    public static async Task<NoContent> RemoveMember(ISender sender, string userId, CancellationToken cancellationToken)
    {
        await sender.Send(new ManageMemberCommand(userId, MemberAction.Remove), cancellationToken);
        return TypedResults.NoContent();
    }
}
