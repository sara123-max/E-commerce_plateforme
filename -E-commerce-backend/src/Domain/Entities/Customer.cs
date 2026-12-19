using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A shop's customer (decision D3: real accounts; D13: the login is an Identity user whose
/// UserName is "&lt;storeId&gt;:&lt;normalized email or phone&gt;").
/// Tenant-owned: the same person buying in two shops has two separate customer records.
/// Email, phone and UserId are each unique per shop.
/// </summary>
public class Customer : BaseTenantEntity
{
    public const int FullNameMaxLength = 150;
    public const int BlockedReasonMaxLength = 500;

    // Required by EF Core.
    private Customer()
    {
    }

    /// <summary>Identity user id of the customer's login.</summary>
    public string UserId { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    /// <summary>Lower-case. At least one of Email / Phone is required (login by email or phone).</summary>
    public string? Email { get; private set; }
    public string? Phone { get; private set; }

    public bool IsBlocked { get; private set; }
    public string? BlockedReason { get; private set; }

    /// <summary>
    /// Old single free-text note (Phase 1), never written by the application. Replaced by <see cref="Notes"/>
    /// (dated, signed notes, D33). The column is kept so no data is deleted without approval.
    /// </summary>
    public string? InternalNotes { get; set; }

    public ICollection<CustomerAddress> Addresses { get; private set; } = new List<CustomerAddress>();

    /// <summary>Internal notes of the shop's staff (D33): dated, signed, never shown to the customer.</summary>
    public ICollection<CustomerNote> Notes { get; private set; } = new List<CustomerNote>();

    public static Customer Create(string userId, string fullName, string? email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException("Le compte utilisateur est obligatoire.");
        }

        var customer = new Customer { UserId = userId };
        customer.UpdateProfile(fullName, email, phone);
        return customer;
    }

    public void UpdateProfile(string fullName, string? email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Le nom complet est obligatoire.");
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        var normalizedPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

        if (normalizedEmail is null && normalizedPhone is null)
        {
            throw new DomainException("Un e-mail ou un numéro de téléphone est obligatoire.");
        }

        FullName = fullName.Trim();
        Email = normalizedEmail;
        Phone = normalizedPhone;
    }

    /// <summary>The shop changes the customer's name (D33). Email and phone are the login: never changed here.</summary>
    public void Rename(string fullName)
    {
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw new DomainException("Le nom complet est obligatoire.");
        }

        if (name.Length > FullNameMaxLength)
        {
            throw new DomainException($"Le nom est trop long ({FullNameMaxLength} caractères maximum).");
        }

        FullName = name;
    }

    /// <summary>
    /// Blocks the customer (D33): no login, no refresh, every request refused. The reason is required; it is
    /// shown to the staff only.
    /// </summary>
    public void Block(string reason)
    {
        if (IsBlocked)
        {
            throw new DomainException("Ce client est déjà bloqué.");
        }

        var trimmed = reason?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException("Indiquez la raison du blocage.");
        }

        if (trimmed.Length > BlockedReasonMaxLength)
        {
            throw new DomainException($"La raison est trop longue ({BlockedReasonMaxLength} caractères maximum).");
        }

        IsBlocked = true;
        BlockedReason = trimmed;
    }

    public void Unblock()
    {
        if (!IsBlocked)
        {
            throw new DomainException("Ce client n'est pas bloqué.");
        }

        IsBlocked = false;
        BlockedReason = null;
    }

    /// <summary>Adds an internal note of the staff (D33), never shown to the customer.</summary>
    public CustomerNote AddNote(string authorUserId, string authorName, string text, DateTimeOffset now)
    {
        var note = CustomerNote.Create(authorUserId, authorName, text, now);
        Notes.Add(note);
        return note;
    }
}
