using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Customers;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// The shop's customers, merchant side (spec 4.8, US-024..026, D33). Reading (list, file, order history, notes):
/// customers.read (Owner, Administrateur, Gestionnaire commandes, Service client). Rename, block / unblock, add a note:
/// customers.manage (Owner, Administrateur, Service client). The shop always comes from the token, never from the request.
/// </summary>
public class Customers : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/customers";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomers).RequirePermission(Permissions.CustomersRead);
        groupBuilder.MapGet(GetCustomer, "{id:int}").RequirePermission(Permissions.CustomersRead);
        groupBuilder.MapGet(GetCustomerOrders, "{id:int}/orders").RequirePermission(Permissions.CustomersRead);
        groupBuilder.MapPut(RenameCustomer, "{id:int}").RequirePermission(Permissions.CustomersManage);
        groupBuilder.MapPost(BlockCustomer, "{id:int}/block").RequirePermission(Permissions.CustomersManage);
        groupBuilder.MapPost(UnblockCustomer, "{id:int}/unblock").RequirePermission(Permissions.CustomersManage);
        groupBuilder.MapGet(GetCustomerNotes, "{id:int}/notes").RequirePermission(Permissions.CustomersRead);
        groupBuilder.MapPost(AddCustomerNote, "{id:int}/notes").RequirePermission(Permissions.CustomersManage);
    }

    public sealed record RenameCustomerRequest(string FullName);

    public sealed record BlockCustomerRequest(string Reason);

    public sealed record AddCustomerNoteRequest(string Text);

    [EndpointSummary("List customers")]
    [EndpointDescription(
        "The shop's customers with their number of orders, total spent (delivered orders) and last order. " +
        "search: name, email or phone; status: Active | Blocked; sort: Recent (default) | Name | TotalSpent | LastOrder; " +
        "page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<CustomerListItemDto>>> GetCustomers(
        [AsParameters] GetCustomersQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("Customer file")]
    [EndpointDescription("Contact, status, addresses, order statistics and the number of internal notes.")]
    public static async Task<Ok<CustomerDetailsDto>> GetCustomer(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCustomerQuery(id), cancellationToken));

    [EndpointSummary("Customer's orders")]
    [EndpointDescription("The customer's orders, newest first. page, pageSize ≤ 100.")]
    public static async Task<Ok<PagedResult<CustomerFileOrderDto>>> GetCustomerOrders(
        int id, int? page, int? pageSize, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCustomerOrdersQuery(id, page, pageSize), cancellationToken));

    [EndpointSummary("Rename a customer")]
    [EndpointDescription("Only the name can be changed: the email and the phone are the customer's login.")]
    public static async Task<Ok<CustomerDetailsDto>> RenameCustomer(
        int id, RenameCustomerRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new RenameCustomerCommand(id, request.FullName), cancellationToken));

    [EndpointSummary("Block a customer")]
    [EndpointDescription(
        "reason is required (staff only). The customer can no longer log in and their open sessions are refused at once.")]
    public static async Task<Ok<CustomerDetailsDto>> BlockCustomer(
        int id, BlockCustomerRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new BlockCustomerCommand(id, request.Reason), cancellationToken));

    [EndpointSummary("Unblock a customer")]
    public static async Task<Ok<CustomerDetailsDto>> UnblockCustomer(int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new UnblockCustomerCommand(id), cancellationToken));

    [EndpointSummary("Customer's internal notes")]
    [EndpointDescription("Newest first. Never shown to the customer.")]
    public static async Task<Ok<IReadOnlyList<CustomerNoteDto>>> GetCustomerNotes(
        int id, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetCustomerNotesQuery(id), cancellationToken));

    [EndpointSummary("Add an internal note")]
    [EndpointDescription("Dated and signed with the staff member's name. Never shown to the customer.")]
    public static async Task<Created<CustomerNoteDto>> AddCustomerNote(
        int id, AddCustomerNoteRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var note = await sender.Send(new AddCustomerNoteCommand(id, request.Text), cancellationToken);
        return TypedResults.Created($"{RoutePrefix}/{id}/notes", note);
    }
}
