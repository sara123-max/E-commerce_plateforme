namespace CleanArchitecture.Domain.Enums;

/// <summary>Subscription lifecycle (decision D2): Trial, then Pending until the Super Admin confirms the offline payment.</summary>
public enum SubscriptionStatus
{
    Trial = 1,
    Pending = 2,
    Active = 3,
    Expired = 4,
    Cancelled = 5,
    Suspended = 6
}
