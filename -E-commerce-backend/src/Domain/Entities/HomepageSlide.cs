using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A slide of the home page slider (US-072, D55): an image or a collage of 2 or 3 images side by side, an optional
/// title and text, and an optional button.
/// The button always leads to a page of the shop (<see cref="HomepageLinkType"/>), never to another website.
/// A linked category or product is not a foreign key: when it is deleted or hidden later, the storefront simply
/// sends the button to the catalogue.
/// </summary>
public class HomepageSlide : BaseTenantEntity
{
    // Required by EF Core.
    private HomepageSlide()
    {
    }

    /// <summary>0 = first slide.</summary>
    public int Position { get; private set; }

    /// <summary>The first (or only) image.</summary>
    public int ImageId { get; private set; }
    public HomepageImage Image { get; private set; } = null!;

    /// <summary>Second and third images of a collage (shown side by side); null for a single image.</summary>
    public int? Image2Id { get; private set; }
    public HomepageImage? Image2 { get; private set; }
    public int? Image3Id { get; private set; }
    public HomepageImage? Image3 { get; private set; }

    public string? Title { get; private set; }
    public string? Text { get; private set; }

    /// <summary>Text of the button; no button when empty.</summary>
    public string? ButtonLabel { get; private set; }

    /// <summary>Where the button leads; set exactly when there is a button.</summary>
    public HomepageLinkType? LinkType { get; private set; }

    /// <summary>The category, for <see cref="HomepageLinkType.Category"/> only.</summary>
    public int? LinkCategoryId { get; private set; }

    /// <summary>The product, for <see cref="HomepageLinkType.Product"/> only.</summary>
    public int? LinkProductId { get; private set; }

    /// <summary>Where the title, text and button sit on the image.</summary>
    public HomepageTextPosition TextPosition { get; private set; } = HomepageTextPosition.Left;

    /// <summary>The part of the images kept when the banner crops them (centre by default).</summary>
    public HomepageImageFocus ImageFocus { get; private set; } = HomepageImageFocus.Center;

    /// <summary>The images in collage order (1 to 3). The image navigations must be loaded.</summary>
    public IReadOnlyList<HomepageImage> ImagesInOrder() =>
        new[] { Image, Image2, Image3 }.OfType<HomepageImage>().ToList();

    /// <summary>The ids of the images in collage order.</summary>
    public IReadOnlyList<int> ImageIdsInOrder() =>
        new int?[] { ImageId, Image2Id, Image3Id }.OfType<int>().ToList();

    public static HomepageSlide Create(
        int position, HomepageImage image, string? title, string? text, string? buttonLabel,
        HomepageLinkType? linkType, int? linkCategoryId, int? linkProductId,
        HomepageTextPosition textPosition = HomepageTextPosition.Left,
        HomepageImageFocus imageFocus = HomepageImageFocus.Center) =>
        Create(position, [image], title, text, buttonLabel, linkType, linkCategoryId, linkProductId, textPosition, imageFocus);

    /// <summary>A slide with one image, or a collage of 2 or 3 different images (in this order).</summary>
    public static HomepageSlide Create(
        int position, IReadOnlyList<HomepageImage> images, string? title, string? text, string? buttonLabel,
        HomepageLinkType? linkType, int? linkCategoryId, int? linkProductId,
        HomepageTextPosition textPosition = HomepageTextPosition.Left,
        HomepageImageFocus imageFocus = HomepageImageFocus.Center)
    {
        ArgumentNullException.ThrowIfNull(images);

        if (!Enum.IsDefined(imageFocus))
        {
            throw new DomainException("Partie de l'image inconnue.");
        }

        if (images.Count is < 1 or > HomepageRules.MaxImagesPerSlide || images.Any(i => i is null))
        {
            throw new DomainException($"Une diapositive a 1 à {HomepageRules.MaxImagesPerSlide} images.");
        }

        if (images.Distinct().Count() != images.Count)
        {
            throw new DomainException("Choisissez des images différentes pour le collage.");
        }

        if (!Enum.IsDefined(textPosition))
        {
            throw new DomainException("Position du texte inconnue.");
        }

        if (position < 0)
        {
            throw new DomainException("La position d'une diapositive ne peut pas être négative.");
        }

        title = Clean(title, HomepageRules.SlideTitleMaxLength, "Le titre");
        text = Clean(text, HomepageRules.SlideTextMaxLength, "Le texte");
        buttonLabel = Clean(buttonLabel, HomepageRules.ButtonLabelMaxLength, "Le texte du bouton");

        if (buttonLabel is null)
        {
            if (linkType is not null || linkCategoryId is not null || linkProductId is not null)
            {
                throw new DomainException("Un lien a besoin d'un texte de bouton.");
            }
        }
        else
        {
            EnsureValidLink(linkType, linkCategoryId, linkProductId);
        }

        return new HomepageSlide
        {
            Position = position,
            Image = images[0],
            ImageId = images[0].Id,
            Image2 = images.Count > 1 ? images[1] : null,
            Image2Id = images.Count > 1 ? images[1].Id : null,
            Image3 = images.Count > 2 ? images[2] : null,
            Image3Id = images.Count > 2 ? images[2].Id : null,
            Title = title,
            Text = text,
            ButtonLabel = buttonLabel,
            LinkType = linkType,
            LinkCategoryId = linkCategoryId,
            LinkProductId = linkProductId,
            TextPosition = textPosition,
            ImageFocus = imageFocus,
        };
    }

    /// <summary>The button needs a destination, and only the destination of its kind.</summary>
    public static void EnsureValidLink(HomepageLinkType? linkType, int? linkCategoryId, int? linkProductId)
    {
        switch (linkType)
        {
            case null:
                throw new DomainException("Choisissez où mène le bouton.");
            case HomepageLinkType.Category when linkCategoryId is null || linkProductId is not null:
                throw new DomainException("Choisissez la catégorie vers laquelle mène le bouton.");
            case HomepageLinkType.Product when linkProductId is null || linkCategoryId is not null:
                throw new DomainException("Choisissez le produit vers lequel mène le bouton.");
            case HomepageLinkType.Catalogue or HomepageLinkType.Promotions when linkCategoryId is not null || linkProductId is not null:
                throw new DomainException("Ce lien ne vise ni une catégorie ni un produit.");
            case HomepageLinkType.Catalogue or HomepageLinkType.Promotions or HomepageLinkType.Category or HomepageLinkType.Product:
                return;
            default:
                throw new DomainException("Lien inconnu.");
        }
    }

    private static string? Clean(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{label} est trop long ({maxLength} caractères maximum).");
        }

        return trimmed;
    }
}
