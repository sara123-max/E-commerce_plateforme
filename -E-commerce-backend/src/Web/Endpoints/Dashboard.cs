using CleanArchitecture.Application.Features.Dashboard;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Merchant dashboard figures (US-052…054, D36): dashboard.view (Owner, Administrateur). Computed from the CURRENT shop's
/// stored orders only. from / to are shop days (yyyy-MM-dd), both included.
/// </summary>
public class Dashboard : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/dashboard";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequirePermission(Permissions.DashboardView);

        groupBuilder.MapGet(GetDashboardKpis, "kpis");
        groupBuilder.MapGet(GetSalesChart, "sales");
        groupBuilder.MapGet(GetTopProducts, "top-products");
        groupBuilder.MapGet(GetDashboardToday, "today");
        groupBuilder.MapGet(GetMostViewedProducts, "most-viewed-products");
        groupBuilder.MapGet(GetLoyalCustomers, "loyal-customers");
    }

    [EndpointSummary("Key figures")]
    [EndpointDescription(
        "revenue (totals of orders delivered in the period, delivery and discount included; returned orders excluded), orders " +
        "(placed in the period, cancelled excluded), productsSold (units of delivered orders), customers (accounts), " +
        "newCustomers and visits (storefront visitors per day). previous: the same figures for the period of the same length " +
        "just before; changes: the change in percent (null when the previous value is 0). Default period: the last 30 days.")]
    public static async Task<Ok<DashboardKpisDto>> GetDashboardKpis(
        [AsParameters] GetDashboardKpisQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Sales chart")]
    [EndpointDescription(
        "granularity Day (default, last 30 days, at most 366 days) or Month (default: the last 12 months). Every day / month " +
        "of the period is present, 0 when nothing was sold.")]
    public static async Task<Ok<SalesChartDto>> GetSalesChart(
        [AsParameters] GetSalesChartQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Most popular products")]
    [EndpointDescription(
        "Ranked by units sold in the orders delivered in the period (variants added to their product), from the order lines' " +
        "copies: a deleted product keeps its sales (productId null). limit 1–50 (default 10).")]
    public static async Task<Ok<IReadOnlyList<TopProductDto>>> GetTopProducts(
        [AsParameters] GetTopProductsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Today")]
    [EndpointDescription(
        "visitorsNow (seen in the last 5 minutes), today's visits, orders (cancelled excluded) and orderedAmount, each with " +
        "yesterday up to the same time of day.")]
    public static async Task<Ok<DashboardTodayDto>> GetDashboardToday(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDashboardTodayQuery(), cancellationToken));

    [EndpointSummary("Most viewed products")]
    [EndpointDescription(
        "Ranked by unique views (one per visitor, product and day) in the period. totalViews: all products. limit 1–50 " +
        "(default 5). Default period: the last 30 days.")]
    public static async Task<Ok<MostViewedProductsDto>> GetMostViewedProducts(
        [AsParameters] GetMostViewedProductsQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Most loyal customers")]
    [EndpointDescription(
        "Ranked by delivered orders, then total spent (delivered orders, since the first order). lastOrderAt: latest order " +
        "placed (cancelled excluded). limit 1–50 (default 5).")]
    public static async Task<Ok<IReadOnlyList<LoyalCustomerDto>>> GetLoyalCustomers(
        [AsParameters] GetLoyalCustomersQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));
}
