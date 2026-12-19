namespace CleanArchitecture.Application.Common.Tenancy;

/// <summary>
/// What the team of the current shop may do (D39, D40), decided by the tenant resolution on every request from the
/// database (shop status and running subscription), never from the token.
/// </summary>
public enum ShopAccess
{
    /// <summary>Shop active and trial / paid period running.</summary>
    Full = 1,

    /// <summary>Trial or subscription over: reading only, except the subscription endpoints (D39).</summary>
    ReadOnly = 2,

    /// <summary>Shop suspended (or closed) by the platform: every shop request is refused (D40).</summary>
    Suspended = 3
}

/// <summary>Machine-readable codes sent in the 403 answers (ProblemDetails extension "code"), for the frontend.</summary>
public static class ShopAccessCodes
{
    public const string Suspended = "store_suspended";
    public const string SubscriptionInactive = "subscription_inactive";

    public const string SuspendedTitle = "Boutique suspendue.";

    public const string SuspendedDetail =
        "Votre boutique a été suspendue par l'équipe TuniShop. Ses données sont conservées. Contactez le support pour la réactiver.";

    public const string SubscriptionInactiveTitle = "Abonnement inactif.";

    public const string SubscriptionInactiveDetail =
        "Votre essai gratuit ou votre abonnement est terminé : la boutique est en lecture seule. Choisissez un plan pour la réactiver.";
}
