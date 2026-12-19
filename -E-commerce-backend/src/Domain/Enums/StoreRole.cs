namespace CleanArchitecture.Domain.Enums;

/// <summary>The 5 fixed shop roles (decision D11). Permissions per role are defined in code.</summary>
public enum StoreRole
{
    Owner = 1,
    Administrator = 2,
    ProductManager = 3,
    OrderManager = 4,
    CustomerService = 5
}
