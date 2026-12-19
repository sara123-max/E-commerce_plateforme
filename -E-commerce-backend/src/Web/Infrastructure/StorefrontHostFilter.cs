using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Tenancy;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Storefront and customer endpoints only answer on a shop's own address ("fashion.localhost", later
/// "fashion.tunishop.com"): the shop comes from the request host (CLAUDE.md §5). Called on the platform address
/// (e.g. by a merchant's token), they answer 404, like an unknown shop. The middleware has already refused
/// unknown, suspended or closed shops (404 / 503) before this filter runs.
/// </summary>
public sealed class StorefrontHostFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var options = http.RequestServices.GetRequiredService<IOptions<TenancyOptions>>().Value;
        var tenant = http.RequestServices.GetRequiredService<ITenantContext>();

        if (SubdomainParser.GetShopSubdomain(http.Request.Host.Host, options.RootDomains) is null || !tenant.HasStore)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Boutique introuvable.");
        }

        return await next(context);
    }
}

public static class StorefrontHostFilterExtensions
{
    /// <summary>Every endpoint of the group answers only on a shop's subdomain.</summary>
    public static RouteGroupBuilder RequireStorefrontHost(this RouteGroupBuilder group) =>
        group.AddEndpointFilter<StorefrontHostFilter>();
}
