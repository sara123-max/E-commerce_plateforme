namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Kind of delivery method (shown to the customer with an icon). For now every type delivers to the customer's
/// address: collecting in the shop without an address, and relay points, come later.
/// </summary>
public enum DeliveryType
{
    HomeDelivery = 1,
    StorePickup = 2,
    RelayPoint = 3,
    Express = 4
}
