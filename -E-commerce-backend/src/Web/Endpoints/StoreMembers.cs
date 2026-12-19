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
    }

    [EndpointSummary("Shop staff")]
    [EndpointDescription("Members of the current shop with their role and status (permission members.manage).")]
    public static async Task<Ok<IReadOnlyList<StoreMemberDto>>> GetStoreMembers(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStoreMembersQuery(), cancellationToken));
}
