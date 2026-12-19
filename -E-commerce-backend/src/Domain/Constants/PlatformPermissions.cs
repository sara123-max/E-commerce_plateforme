namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Platform permission codes (decision D50). Separate from the shop permissions (<see cref="Permissions"/>): a shop role
/// never grants one, and the SuperAdmin role grants no shop permission (D19). Like D11, they live in code: the mapping
/// platform role → permissions is below. They are checked against the account's roles read from the database on every
/// request, never from the token alone.
/// </summary>
public static class PlatformPermissions
{
    /// <summary>List and read the shops (US-059).</summary>
    public const string StoresRead = "platform.stores.read";

    /// <summary>Suspend and reactivate a shop (US-060).</summary>
    public const string StoresSuspend = "platform.stores.suspend";

    /// <summary>Open a support access inside a shop (D19).</summary>
    public const string StoresAccess = "platform.stores.access";

    public const string PlansRead = "platform.plans.read";
    public const string PlansWrite = "platform.plans.write";

    /// <summary>Subscriptions of every shop, their history and the payments waiting for confirmation (US-061).</summary>
    public const string SubscriptionsRead = "platform.subscriptions.read";

    /// <summary>Confirm an offline payment (D2, US-056).</summary>
    public const string SubscriptionsConfirm = "platform.subscriptions.confirm";

    /// <summary>The whole audit log (US-064…067).</summary>
    public const string AuditRead = "platform.audit.read";

    /// <summary>Resource monitoring and system logs (US-062, US-063).</summary>
    public const string MonitoringRead = "platform.monitoring.read";

    /// <summary>Every platform permission code, in a stable order.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        StoresRead, StoresSuspend, StoresAccess,
        PlansRead, PlansWrite,
        SubscriptionsRead, SubscriptionsConfirm,
        AuditRead, MonitoringRead,
    ];

    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> ByRole =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            // The TuniShop platform administrator: every platform permission.
            [Roles.SuperAdmin] = new HashSet<string>(All, StringComparer.Ordinal),
        };

    /// <summary>True when one of the account's platform roles (read from the database) grants the permission.</summary>
    public static bool Has(IEnumerable<string> platformRoles, string permission) =>
        platformRoles.Any(role => ByRole.TryGetValue(role, out var permissions) && permissions.Contains(permission));
}
