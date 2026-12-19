using CleanArchitecture.Application.Features.Account;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>The signed-in user's account. Requires a valid access token.</summary>
public class Account : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/account";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization();

        groupBuilder.MapGet(GetMe, "me");
        groupBuilder.MapGet(GetMyMemberships, "memberships");
    }

    [EndpointSummary("Current user")]
    [EndpointDescription("The signed-in user, the shop of the session, the role in that shop and its permissions (computed by the server).")]
    public static async Task<Ok<MeDto>> GetMe(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMeQuery(), cancellationToken));

    [EndpointSummary("My shops")]
    [EndpointDescription("Every shop the signed-in user belongs to, with the role in each.")]
    public static async Task<Ok<IReadOnlyList<MembershipDto>>> GetMyMemberships(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyMembershipsQuery(), cancellationToken));
}
