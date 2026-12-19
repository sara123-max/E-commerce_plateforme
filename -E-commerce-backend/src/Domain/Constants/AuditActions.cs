namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Values of <c>AuditLog.Action</c>. Platform events (no shop yet, or failures) have StoreId null and are
/// visible to the Super Admin only. Never put passwords, codes or tokens in an audit line.
/// </summary>
public static class AuditActions
{
    // Sign-up (D18)
    public const string RegistrationStarted = "Registration.Started";
    public const string RegistrationVerified = "Registration.Verified";
    public const string RegistrationVerificationFailed = "Registration.VerificationFailed";
    public const string AccountCreated = "Account.Created";
    public const string StoreCreated = "Store.Created";

    // Membership changes (invitations, role changes and disabling will use the same family later).
    public const string MemberAdded = "StoreMember.Added";

    // Login and sessions
    public const string LoginSucceeded = "Auth.LoginSucceeded";
    public const string LoginFailed = "Auth.LoginFailed";
    public const string AccountLocked = "Auth.AccountLocked";
    public const string RefreshTokenReused = "Auth.RefreshTokenReused";
    public const string SessionsRevoked = "Auth.SessionsRevoked";

    // Password recovery (D17)
    public const string PasswordResetRequested = "Password.ResetRequested";
    public const string PasswordResetCompleted = "Password.ResetCompleted";
    public const string PasswordResetFailed = "Password.ResetFailed";

    // Super Admin support access (D19)
    /// <summary>The Super Admin opened a support access to a shop (D19).</summary>
    public const string PlatformAdminStoreAccess = "Admin.StoreAccess.Opened";

    /// <summary>One HTTP request made by the Super Admin inside a shop (D19).</summary>
    public const string PlatformAdminRequest = "Admin.StoreAccess.Request";

    // Orders (Phase 5)
    public const string OrderStatusChanged = "Order.StatusChanged";

    // Customers (Phase 5, D33)
    public const string CustomerRenamed = "Customer.Renamed";
    public const string CustomerBlocked = "Customer.Blocked";
    public const string CustomerUnblocked = "Customer.Unblocked";

    // SaaS plans (Phase 6, platform-level: StoreId null)
    public const string PlanCreated = "Plan.Created";
    public const string PlanUpdated = "Plan.Updated";
    public const string PlanActivated = "Plan.Activated";
    public const string PlanDeactivated = "Plan.Deactivated";

    // Subscriptions (Phase 6, D41–D44)
    public const string SubscriptionRequested = "Subscription.Requested";
    public const string SubscriptionRequestWithdrawn = "Subscription.RequestWithdrawn";
    public const string SubscriptionPaymentConfirmed = "Subscription.PaymentConfirmed";
    public const string SubscriptionCancellationRequested = "Subscription.CancellationRequested";

    /// <summary>A period was closed by the hourly task (expired, or cancelled at its end). No user: done by the system.</summary>
    public const string SubscriptionEnded = "Subscription.Ended";

    // Shop suspension (Phase 6, US-060, D40)
    public const string StoreSuspended = "Store.Suspended";
    public const string StoreReactivated = "Store.Reactivated";
}
