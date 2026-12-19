namespace CleanArchitecture.Domain.Enums;

/// <summary>Billing period chosen for a subscription (decision D7: yearly = 2 months free).</summary>
public enum BillingPeriod
{
    Monthly = 1,
    Yearly = 2
}
