using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A delivery address of a customer. Tenant-owned; the database also guarantees that an address
/// and its customer belong to the same shop (composite foreign key CustomerId + StoreId).
/// A customer has at most one default address.
/// </summary>
public class CustomerAddress : BaseTenantEntity
{
    // Required by EF Core.
    private CustomerAddress()
    {
    }

    public int CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;

    /// <summary>Optional label chosen by the customer, e.g. "Maison", "Bureau".</summary>
    public string? Label { get; set; }

    public string FullName { get; private set; } = string.Empty;
    public string Phone { get; private set; } = string.Empty;
    public string Street { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;

    /// <summary>Tunisian governorate (e.g. "Tunis", "Sfax", "Sousse").</summary>
    public string Governorate { get; private set; } = string.Empty;

    public string? PostalCode { get; set; }

    public bool IsDefault { get; set; }

    public static CustomerAddress Create(
        string fullName, string phone, string street, string city, string governorate,
        string? postalCode = null, string? label = null)
    {
        var address = new CustomerAddress
        {
            PostalCode = string.IsNullOrWhiteSpace(postalCode) ? null : postalCode.Trim(),
            Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim(),
        };
        address.Update(fullName, phone, street, city, governorate);
        return address;
    }

    public void Update(string fullName, string phone, string street, string city, string governorate)
    {
        FullName = Required(fullName, "Le nom du destinataire est obligatoire.");
        Phone = Required(phone, "Le téléphone est obligatoire.");
        Street = Required(street, "L'adresse est obligatoire.");
        City = Required(city, "La ville est obligatoire.");
        Governorate = Required(governorate, "Le gouvernorat est obligatoire.");
    }

    private static string Required(string value, string message) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainException(message) : value.Trim();
}
