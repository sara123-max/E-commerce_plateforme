namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Writes one storefront page view (D51) with a single database upsert, so simultaneous page views never lose a count.
/// The shop id always comes from the resolved tenant (the request host), never from the browser.
/// </summary>
public interface IVisitRecorder
{
    /// <param name="productId">A product page of THIS shop (already checked), or null for any other page.</param>
    Task RecordAsync(int storeId, Guid visitorId, DateOnly day, DateTimeOffset at, int? productId, CancellationToken cancellationToken);
}
