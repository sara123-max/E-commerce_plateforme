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

    // Membership changes
    public const string MemberAdded = "StoreMember.Added";
    public const string MemberDisabled = "StoreMember.Disabled";
    public const string MemberEnabled = "StoreMember.Enabled";

    /// <summary>A member was removed from the shop: the membership only, never the account (D52).</summary>
    public const string MemberRemoved = "StoreMember.Removed";

    // Staff invitations (US-010…012, D52). Never the token: masked contact, role and channel only.
    public const string InvitationSent = "Invitation.Sent";
    public const string InvitationResent = "Invitation.Resent";
    public const string InvitationRevoked = "Invitation.Revoked";
    public const string InvitationAccepted = "Invitation.Accepted";
    public const string InvitationAcceptFailed = "Invitation.AcceptFailed";

    /// <summary>A staff user opened another of their shops (switch shop, D52).</summary>
    public const string StoreSwitched = "Auth.StoreSwitched";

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

    /// <summary>A member of the staff wrote an internal comment on an order (US-023).</summary>
    public const string OrderCommentAdded = "Order.CommentAdded";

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

    /// <summary>The home page was published (US-072, D55): sections, number of slides, featured products.</summary>
    public const string HomepageUpdated = "Homepage.Updated";

    /// <summary>The shop went back to the automatic home page; its own page is kept (D55).</summary>
    public const string HomepageAutomaticEnabled = "Homepage.AutomaticEnabled";

    /// <summary>The shop shows its own home page again (D55).</summary>
    public const string HomepageAutomaticDisabled = "Homepage.AutomaticDisabled";

    // Phase 6 audit (US-064…067, D49)
    public const string Logout = "Auth.Logout";
    public const string OrderCreated = "Order.Created";

    /// <summary>A business record was changed: changed fields with old and new values (automatic, D49).</summary>
    public const string DataUpdated = "Data.Updated";

    /// <summary>A business record was deleted: a copy of its non-sensitive fields is kept (automatic, D49).</summary>
    public const string DataDeleted = "Data.Deleted";
}
