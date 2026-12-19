using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The shop's orders, merchant side (US-020..023, D29, D30). Reading: orders.read (Owner, Administrateur, Gestionnaire
/// commandes, Service client). Status changes: orders.status.update (Owner, Administrateur, Gestionnaire commandes).
/// Internal comments: orders.comment (same as reading). Orders are found by their number in the current shop.
/// </summary>
public class Orders : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/orders";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetOrders).RequirePermission(Permissions.OrdersRead);
        groupBuilder.MapGet(GetOrderStatusCounts, "status-counts").RequirePermission(Permissions.OrdersRead);
        groupBuilder.MapGet(GetOrder, "{number:int}").RequirePermission(Permissions.OrdersRead);
        groupBuilder.MapPost(ChangeOrderStatus, "{number:int}/status").RequirePermission(Permissions.OrdersStatusUpdate);
        groupBuilder.MapGet(GetOrderComments, "{number:int}/comments").RequirePermission(Permissions.OrdersRead);
        groupBuilder.MapPost(AddOrderComment, "{number:int}/comments").RequirePermission(Permissions.OrdersComment);
        groupBuilder.MapGet(GetOrderReceipt, "{number:int}/receipt").RequirePermission(Permissions.OrdersInvoice);
    }

    public sealed record ChangeOrderStatusRequest(OrderStatus From, OrderStatus To, string? Note, bool? Restock);

    public sealed record AddOrderCommentRequest(string Text);

    [EndpointSummary("List orders")]
    [EndpointDescription(
        "The shop's orders, most recent first. search: order number or customer name / email / phone; status; " +
        "from / to: order dates (yyyy-MM-dd, both included, shop time); page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<MerchantOrderListItemDto>>> GetOrders(
        [AsParameters] GetOrdersQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Orders per status")]
    [EndpointDescription("Number of orders in each status (every status listed, 0 included).")]
    public static async Task<Ok<IReadOnlyList<OrderStatusCountDto>>> GetOrderStatusCounts(
        ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetOrderStatusCountsQuery(), cancellationToken));

    [EndpointSummary("Order details")]
    [EndpointDescription(
        "Items and amounts as ordered, customer, delivery, payment, history and the statuses it can move to (nextStatuses).")]
    public static async Task<Ok<MerchantOrderDto>> GetOrder(int number, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMerchantOrderQuery(number), cancellationToken));

    [EndpointSummary("Change an order's status")]
    [EndpointDescription(
        "from = the status you saw (409 if the order changed meanwhile), to = one of nextStatuses, optional note. " +
        "Confirmed: the stock is taken (400 if not enough). Cancelled after confirmation: the stock is given back. " +
        "Returned: restock (default true) gives the stock back. Delivered: the payment becomes Paid.")]
    public static async Task<Ok<OrderStatusChangedDto>> ChangeOrderStatus(
        int number, ChangeOrderStatusRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new ChangeOrderStatusCommand(number, request.From, request.To, request.Note, request.Restock), cancellationToken));

    [EndpointSummary("Internal comments of an order")]
    [EndpointDescription("Oldest first. Never shown to the customer.")]
    public static async Task<Ok<IReadOnlyList<OrderCommentDto>>> GetOrderComments(
        int number, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetOrderCommentsQuery(number), cancellationToken));

    [EndpointSummary("Add an internal comment")]
    [EndpointDescription("1 to 1000 characters; dated and signed with the author's name. Never shown to the customer.")]
    public static async Task<Created<OrderCommentDto>> AddOrderComment(
        int number, AddOrderCommentRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var comment = await sender.Send(new AddOrderCommentCommand(number, request.Text), cancellationToken);
        return TypedResults.Created($"{RoutePrefix}/{number}/comments", comment);
    }

    [EndpointSummary("Download the order's receipt (PDF)")]
    [EndpointDescription(
        "\"Bon de commande\" of the order as placed: shop, customer, delivery, items, amounts, payment. " +
        "Not an invoice (no number, no VAT). Needs orders.invoice.")]
    public static async Task<FileContentHttpResult> GetOrderReceipt(int number, ISender sender, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new GetOrderReceiptQuery(number), cancellationToken);
        return TypedResults.File(file.Content, OrderReceiptFile.ContentType, file.FileName);
    }
}
