namespace CleanArchitecture.Domain.Enums;

/// <summary>Why a notification was created (D32).</summary>
public enum NotificationType
{
    /// <summary>A customer placed an order: the shop's staff (in-app) and the shop (email, US-049).</summary>
    NewOrder = 1,
    OrderConfirmed = 2,
    OrderShipped = 3,
    OrderDelivered = 4,
    OrderCancelled = 5,

    /// <summary>The free trial ends soon (D44): the Owner (in-app + email).</summary>
    TrialEnding = 6,

    /// <summary>A paid period ends soon and no renewal is paid yet (D44, US-057): the Owner.</summary>
    SubscriptionEnding = 7,

    /// <summary>The cancellation was recorded (D43, US-058): confirmation email to the Owner.</summary>
    SubscriptionCancellation = 8,

    /// <summary>The Super Admin confirmed the payment: the subscription is active (D41).</summary>
    SubscriptionActivated = 9
}
