using CleanArchitecture.Application.Features.Delivery;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Delivery methods of the current shop (US-073, D23): name, type, carrier, fee, free delivery threshold, zones,
/// delay in days, shown or hidden.
/// Permission delivery.manage (Owner, Administrateur). The shop always comes from the server-side tenant context.
/// </summary>
public class DeliveryMethods : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1/delivery-methods";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetDeliveryMethods).RequirePermission(Permissions.DeliveryManage);
        groupBuilder.MapPost(CreateDeliveryMethod).RequirePermission(Permissions.DeliveryManage);
        groupBuilder.MapPut(UpdateDeliveryMethod, "{id:int}").RequirePermission(Permissions.DeliveryManage);
        groupBuilder.MapDelete(DeleteDeliveryMethod, "{id:int}").RequirePermission(Permissions.DeliveryManage);
    }

    public sealed record DeliveryMethodRequest(
        string Name,
        string? Description,
        DeliveryType Type,
        string Carrier,
        decimal Fee,
        decimal? FreeShippingThreshold,
        IReadOnlyList<string>? Governorates,
        int? MinDays,
        int? MaxDays,
        bool IsActive,
        int SortOrder);

    [EndpointSummary("List delivery methods")]
    [EndpointDescription("Every delivery method of the current shop, in display order.")]
    public static async Task<Ok<IReadOnlyList<DeliveryMethodDto>>> GetDeliveryMethods(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetDeliveryMethodsQuery(), cancellationToken));

    [EndpointSummary("Create a delivery method")]
    [EndpointDescription(
        "At most 20 per shop; names are unique in the shop. Fee in TND (3 decimals), 0 = free; optional free delivery " +
        "from freeShippingThreshold; governorates = where it delivers (at least one); minDays/maxDays both or neither.")]
    public static async Task<Created<DeliveryMethodDto>> CreateDeliveryMethod(
        DeliveryMethodRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var method = await sender.Send(
            new CreateDeliveryMethodCommand(request.Name, request.Description, request.Type, request.Carrier, request.Fee,
                request.FreeShippingThreshold, request.Governorates ?? [], request.MinDays, request.MaxDays,
                request.IsActive, request.SortOrder),
            cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/{method.Id}", method);
    }

    [EndpointSummary("Update a delivery method")]
    [EndpointDescription("Existing orders keep the name and fee they were placed with.")]
    public static async Task<Ok<DeliveryMethodDto>> UpdateDeliveryMethod(
        int id, DeliveryMethodRequest request, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(
            new UpdateDeliveryMethodCommand(id, request.Name, request.Description, request.Type, request.Carrier,
                request.Fee, request.FreeShippingThreshold, request.Governorates ?? [], request.MinDays, request.MaxDays,
                request.IsActive, request.SortOrder),
            cancellationToken));

    [EndpointSummary("Delete a delivery method")]
    [EndpointDescription("Existing orders keep the name and fee they were placed with.")]
    public static async Task<NoContent> DeleteDeliveryMethod(int id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteDeliveryMethodCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
