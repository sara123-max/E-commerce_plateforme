using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Counts every API request, per shop, after the shop was resolved (US-062, D47). In memory only: the numbers start
/// again from zero when the API restarts (said in the monitoring answer).
/// </summary>
public sealed class RequestCountingMiddleware
{
    private readonly RequestDelegate _next;

    public RequestCountingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context, ITenantContext tenantContext, IRequestCounter counter)
    {
        counter.Count(tenantContext.StoreId);
        return _next(context);
    }
}
