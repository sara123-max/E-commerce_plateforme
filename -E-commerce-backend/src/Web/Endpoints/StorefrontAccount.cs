using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Orders;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Espace Client (Phase 4): the signed-in customer's own data, on the shop's own address. Requires a customer
/// token of THIS shop (another shop's token: 403 from the tenant resolver; a staff token: 403 here). A customer
/// only ever reaches their own profile, addresses and orders: another customer's address or order answers 404.
/// </summary>
public class StorefrontAccount : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/storefront/account";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization().RequireStorefrontHost();

        groupBuilder.MapGet(GetMyCustomerProfile, "me");
        groupBuilder.MapPut(UpdateMyCustomerProfile, "me");
        groupBuilder.MapGet(GetMyCustomerAddresses, "addresses");
        groupBuilder.MapPost(CreateMyCustomerAddress, "addresses");
        groupBuilder.MapPut(UpdateMyCustomerAddress, "addresses/{id:int}");
        groupBuilder.MapDelete(DeleteMyCustomerAddress, "addresses/{id:int}");
        groupBuilder.MapGet(GetMyOrders, "orders");
        groupBuilder.MapGet(GetMyOrder, "orders/{number:int}");
        groupBuilder.MapGet(GetMyOrderReceipt, "orders/{number:int}/receipt");
    }

    /// <summary>Body of an address form (the id comes from the address, never from the body).</summary>
    public sealed record AddressRequest(
        string? Label, string FullName, string Phone, string Street, string City, string Governorate,
        string? PostalCode, bool IsDefault);

    [EndpointSummary("My customer profile")]
    [EndpointDescription("Full name, email and phone of the signed-in customer.")]
    public static async Task<Ok<CustomerProfileDto>> GetMyCustomerProfile(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyCustomerProfileQuery(), cancellationToken));

    [EndpointSummary("Update my customer profile")]
    [EndpointDescription("Changes the full name. The email / phone used to log in cannot be changed here.")]
    public static async Task<Ok<CustomerProfileDto>> UpdateMyCustomerProfile(
        ISender sender, UpdateMyCustomerProfileCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(command, cancellationToken));

    [EndpointSummary("My delivery addresses")]
    [EndpointDescription("The signed-in customer's addresses, default first.")]
    public static async Task<Ok<IReadOnlyList<CustomerAddressDto>>> GetMyCustomerAddresses(
        ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyAddressesQuery(), cancellationToken));

    [EndpointSummary("Add a delivery address")]
    [EndpointDescription("At most 10 addresses. The first one is the default address; isDefault=true makes the new one the default.")]
    public static async Task<Created<CustomerAddressDto>> CreateMyCustomerAddress(
        ISender sender, AddressRequest request, CancellationToken cancellationToken)
    {
        var address = await sender.Send(
            new CreateMyAddressCommand(request.Label, request.FullName, request.Phone, request.Street, request.City,
                request.Governorate, request.PostalCode, request.IsDefault),
            cancellationToken);

        return TypedResults.Created($"/api/v1/storefront/account/addresses/{address.Id}", address);
    }

    [EndpointSummary("Edit a delivery address")]
    [EndpointDescription("isDefault=true makes it the default address (the previous default loses the mark).")]
    public static async Task<Ok<CustomerAddressDto>> UpdateMyCustomerAddress(
        int id, ISender sender, AddressRequest request, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdateMyAddressCommand(id, request.Label, request.FullName, request.Phone, request.Street, request.City,
                request.Governorate, request.PostalCode, request.IsDefault),
            cancellationToken));

    [EndpointSummary("Delete a delivery address")]
    [EndpointDescription("When the default address is deleted, the most recent remaining address becomes the default one.")]
    public static async Task<NoContent> DeleteMyCustomerAddress(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteMyAddressCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }

    [EndpointSummary("My orders")]
    [EndpointDescription("The signed-in customer's orders in this shop, most recent first (page, pageSize).")]
    public static async Task<Ok<PagedResult<CustomerOrderSummaryDto>>> GetMyOrders(
        [AsParameters] GetMyOrdersQuery query, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(query, cancellationToken));

    [EndpointSummary("One of my orders")]
    [EndpointDescription("Items, amounts, delivery address and method, payment and status history, by the order number (e.g. 1001).")]
    public static async Task<Ok<CustomerOrderDto>> GetMyOrder(int number, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetMyOrderQuery(number), cancellationToken));

    [EndpointSummary("Download my order's receipt (PDF)")]
    [EndpointDescription("\"Bon de commande\" of one of my orders (not an invoice). Another customer's order answers 404.")]
    public static async Task<FileContentHttpResult> GetMyOrderReceipt(int number, ISender sender, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new GetMyOrderReceiptQuery(number), cancellationToken);
        return TypedResults.File(file.Content, OrderReceiptFile.ContentType, file.FileName);
    }
}
