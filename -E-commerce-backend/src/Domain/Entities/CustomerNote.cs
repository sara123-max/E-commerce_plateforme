using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// An internal note of the shop's staff about a customer (spec 4.8, D33): dated, with its author, never shown to the
/// customer. The author's name is copied so the note still reads well if the staff member leaves the shop.
/// </summary>
public class CustomerNote : BaseTenantEntity
{
    public const int TextMaxLength = 1000;
    public const int AuthorNameMaxLength = 150;

    // Required by EF Core.
    private CustomerNote()
    {
    }

    public int CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;

    public string AuthorUserId { get; private set; } = string.Empty;
    public string AuthorName { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    internal static CustomerNote Create(string authorUserId, string authorName, string text, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(authorUserId))
        {
            throw new DomainException("L'auteur de la note est obligatoire.");
        }

        var trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException("La note est vide.");
        }

        if (trimmed.Length > TextMaxLength)
        {
            throw new DomainException($"La note est trop longue ({TextMaxLength} caractères maximum).");
        }

        var name = string.IsNullOrWhiteSpace(authorName) ? "Équipe" : authorName.Trim();
        return new CustomerNote
        {
            AuthorUserId = authorUserId,
            AuthorName = name.Length > AuthorNameMaxLength ? name[..AuthorNameMaxLength] : name,
            Text = trimmed,
            CreatedAt = now,
        };
    }
}
