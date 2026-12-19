using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Stock;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.Infrastructure.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CleanArchitecture.Web.Endpoints;

/// <summary>
/// Stock management (spec module 9, US-017, US-035). Recording a movement: inventory.manage (Owner,
/// Administrateur, Gestionnaire produits). History and alerts: products.read (every role).
/// </summary>
public class Stock : IEndpointGroup
{
    public static string? RoutePrefix => "/api/v1";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetStockMovements, "products/{productId:int}/stock-movements").RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapPost(RecordStockMovement, "products/{productId:int}/stock-movements").RequirePermission(Permissions.InventoryManage);
        groupBuilder.MapGet(GetStockAlerts, "stock/alerts").RequirePermission(Permissions.ProductsRead);
        groupBuilder.MapGet(GetStockSummary, "stock/summary").RequirePermission(Permissions.ProductsRead);
    }

    /// <summary>
    /// Type: In (restocking), Out (manual exit: breakage, loss…), Adjustment (stock count). Quantity: units for
    /// In/Out, the counted stock for Adjustment. VariantId is required when the product has variants.
    /// </summary>
    public sealed record StockMovementRequest(StockMovementType Type, int Quantity, int? VariantId, string? Reason, string? Reference);

    [EndpointSummary("Stock history of a product")]
    [EndpointDescription("Newest first, paginated. Filters: variantId, type (In, Out, Adjustment).")]
    public static async Task<Ok<PagedResult<StockMovementDto>>> GetStockMovements(
        int productId, int? variantId, StockMovementType? type, int? page, int? pageSize,
        ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStockMovementsQuery(productId, variantId, type, page, pageSize), cancellationToken));

    [EndpointSummary("Record a stock movement")]
    [EndpointDescription("The stock can never become negative. A reason is required for Out and Adjustment.")]
    public static async Task<Created<StockMovementDto>> RecordStockMovement(
        int productId, StockMovementRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var movement = await sender.Send(
            new RecordStockMovementCommand(productId, request.VariantId, request.Type, request.Quantity, request.Reason, request.Reference),
            cancellationToken);

        return TypedResults.Created($"{RoutePrefix}/products/{productId}/stock-movements", movement);
    }

    [EndpointSummary("Stock alerts")]
    [EndpointDescription("Products and variants at or below their alert threshold. Filter: level (Low, OutOfStock).")]
    public static async Task<Ok<PagedResult<StockAlertDto>>> GetStockAlerts(
        StockLevel? level, int? page, int? pageSize, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStockAlertsQuery(level, page, pageSize), cancellationToken));

    [EndpointSummary("Stock alert counts")]
    public static async Task<Ok<StockSummaryDto>> GetStockSummary(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new GetStockSummaryQuery(), cancellationToken));
}
