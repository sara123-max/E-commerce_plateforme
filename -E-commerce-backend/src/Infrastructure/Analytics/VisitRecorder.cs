using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Analytics;

/// <summary>
/// One SQL upsert per page view (D51): "insert the visitor's day, or add one page view to it". The database does both
/// in one step, so two simultaneous page views never overwrite each other. Values are sent as SQL parameters.
/// </summary>
public sealed class VisitRecorder : IVisitRecorder
{
    private readonly ApplicationDbContext _context;

    public VisitRecorder(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task RecordAsync(
        int storeId, Guid visitorId, DateOnly day, DateTimeOffset at, int? productId, CancellationToken cancellationToken)
    {
        var moment = at.ToUniversalTime();

        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO "StoreVisits" ("StoreId", "VisitorId", "Day", "FirstSeenAt", "LastSeenAt", "PageViews")
             VALUES ({storeId}, {visitorId}, {day}, {moment}, {moment}, 1)
             ON CONFLICT ("StoreId", "Day", "VisitorId") DO UPDATE
             SET "LastSeenAt" = GREATEST("StoreVisits"."LastSeenAt", EXCLUDED."LastSeenAt"),
                 "PageViews" = "StoreVisits"."PageViews" + 1
             """,
            cancellationToken);

        if (productId is { } product)
        {
            // Unique views: the same visitor on the same product the same day is counted once.
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 INSERT INTO "ProductViews" ("StoreId", "ProductId", "VisitorId", "Day", "ViewedAt")
                 VALUES ({storeId}, {product}, {visitorId}, {day}, {moment})
                 ON CONFLICT ("StoreId", "ProductId", "Day", "VisitorId") DO NOTHING
                 """,
                cancellationToken);
        }
    }
}
