using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// An internal comment of the shop's staff on an order (US-023): dated, with its author, never shown to the customer.
/// The author's name is copied so the comment still reads well if the staff member leaves the shop.
/// </summary>
public class OrderComment : BaseTenantEntity
{
    public const int TextMaxLength = 1000;
    public const int AuthorNameMaxLength = 150;

    // Required by EF Core.
    private OrderComment()
    {
    }

    public int OrderId { get; private set; }
    public Order Order { get; private set; } = null!;

    public string AuthorUserId { get; private set; } = string.Empty;
    public string AuthorName { get; private set; } = string.Empty;
    public string Text { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    internal static OrderComment Create(string authorUserId, string authorName, string text, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(authorUserId))
        {
            throw new DomainException("L'auteur du commentaire est obligatoire.");
        }

        var trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException("Le commentaire est vide.");
        }

        if (trimmed.Length > TextMaxLength)
        {
            throw new DomainException($"Le commentaire est trop long ({TextMaxLength} caractères maximum).");
        }

        var name = string.IsNullOrWhiteSpace(authorName) ? "Équipe" : authorName.Trim();
        return new OrderComment
        {
            AuthorUserId = authorUserId,
            AuthorName = name.Length > AuthorNameMaxLength ? name[..AuthorNameMaxLength] : name,
            Text = trimmed,
            CreatedAt = now,
        };
    }
}
