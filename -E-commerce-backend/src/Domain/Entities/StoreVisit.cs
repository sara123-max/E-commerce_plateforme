using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One visitor of a shop's storefront on one shop day (D51). <see cref="VisitorId"/> is a random number created by the
/// visitor's browser: no name, no account, no IP address is stored. "Visits" of a day = rows of that day; "visitors right
/// now" = rows seen in the last minutes. Written by one SQL upsert per page view (no lost update under load).
/// </summary>
public class StoreVisit : BaseEntity, ITenantOwned
{
    // Required by EF Core.
    private StoreVisit()
    {
    }

    public int StoreId { get; set; }

    public Guid VisitorId { get; private set; }

    /// <summary>The shop's day (its time zone).</summary>
    public DateOnly Day { get; private set; }

    public DateTimeOffset FirstSeenAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    /// <summary>Storefront pages seen by this visitor on this day.</summary>
    public int PageViews { get; private set; }
}
