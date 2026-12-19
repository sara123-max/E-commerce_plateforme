namespace CleanArchitecture.Domain.Enums;

/// <summary>Lifecycle of a shop. Only Active shops serve their public storefront.</summary>
public enum StoreStatus
{
    Active = 1,
    Suspended = 2,
    Closed = 3
}
