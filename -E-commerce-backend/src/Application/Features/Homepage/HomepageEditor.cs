using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.Features.Homepage;

// Home page editor of the CURRENT shop (US-072, D55). Every query goes through the tenant filter: an image, a category
// or a product of another shop simply does not exist here.

// ─── Read ────────────────────────────────────────────────────────────────────────────────────────────

public sealed record GetHomepageEditorQuery : IRequest<HomepageEditorDto>;

public sealed class GetHomepageEditorQueryHandler : IRequestHandler<GetHomepageEditorQuery, HomepageEditorDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IFileStorage _storage;

    public GetHomepageEditorQueryHandler(IApplicationDbContext context, ITenantContext tenant, IFileStorage storage)
    {
        _context = context;
        _tenant = tenant;
        _storage = storage;
    }

    public Task<HomepageEditorDto> Handle(GetHomepageEditorQuery request, CancellationToken cancellationToken) =>
        HomepageEditorReader.ReadAsync(_context, _storage, _tenant.RequiredStoreId, cancellationToken);
}

internal static class HomepageEditorReader
{
    public static async Task<HomepageEditorDto> ReadAsync(
        IApplicationDbContext context, IFileStorage storage, int storeId, CancellationToken cancellationToken)
    {
        var (isCustomized, sections) = await HomepageSupport.SectionsAsync(context, cancellationToken);
        var automatic = await HomepageSupport.UsesAutomaticPageAsync(context, storeId, cancellationToken);

        var slides = await context.HomepageSlides
            .AsNoTracking()
            .Include(s => s.Image)
            .Include(s => s.Image2)
            .Include(s => s.Image3)
            .OrderBy(s => s.Position)
            .ToListAsync(cancellationToken);

        var featured = await context.HomepageFeaturedProducts
            .AsNoTracking()
            .OrderBy(f => f.Position)
            .Select(f => new
            {
                f.ProductId,
                f.Product.Name,
                ThumbnailKey = f.Product.Images.Where(i => i.IsPrimary).Select(i => i.ThumbnailKey).FirstOrDefault(),
                f.Product.Price,
                f.Product.PromoPrice,
                f.Product.Status,
            })
            .ToListAsync(cancellationToken);

        return new HomepageEditorDto(
            isCustomized,
            !isCustomized || automatic,
            isCustomized ? sections.Max(s => s.Created) : null,
            [.. sections.Select(s => new HomepageSectionDto(s.Type, s.IsVisible))],
            [.. slides.Select(s => new HomepageSlideDto(
                HomepageSupport.ToDto(s.Image, storage),
                [.. s.ImagesInOrder().Select(i => HomepageSupport.ToDto(i, storage))],
                s.Title, s.Text, s.ButtonLabel, HomepageSupport.LinkOf(s),
                s.TextPosition, s.ImageFocus))],
            [.. featured.Select(f => new HomepageFeaturedProductDto(
                f.ProductId, f.Name, f.ThumbnailKey is null ? null : storage.GetPublicUrl(f.ThumbnailKey),
                f.Price, f.PromoPrice, f.Status))]);
    }
}

// ─── Save (publish) ──────────────────────────────────────────────────────────────────────────────────

public sealed record HomepageSectionInput(HomepageSectionType Type, bool IsVisible);

/// <param name="ImageId">The image of a single-image slide.</param>
/// <param name="ImageIds">For a collage: its 2 or 3 images in order (when given, ImageId is ignored).</param>
public sealed record HomepageSlideInput(
    int ImageId,
    string? Title,
    string? Text,
    string? ButtonLabel,
    HomepageLinkType? LinkType,
    int? LinkCategoryId,
    int? LinkProductId,
    HomepageTextPosition? TextPosition = null,
    IReadOnlyList<int>? ImageIds = null,
    HomepageImageFocus? ImageFocus = null)
{
    /// <summary>The slide's images in order: ImageIds for a collage, otherwise the single ImageId.</summary>
    public IReadOnlyList<int> AllImageIds() => ImageIds is { Count: > 0 } ? ImageIds : [ImageId];
}

/// <summary>
/// Publishes the whole home page at once: every editable section (each once, in page order, shown or hidden), up to
/// 5 slides and up to 12 featured products, in order. Replaces the previous page; banner images no longer used are
/// deleted. Field errors: "sections", "slides", "slides[i].image|title|text|buttonLabel|link|textPosition",
/// "featuredProducts".
/// </summary>
public sealed record SaveHomepageCommand(
    IReadOnlyList<HomepageSectionInput> Sections,
    IReadOnlyList<HomepageSlideInput> Slides,
    IReadOnlyList<int> FeaturedProductIds) : IRequest<HomepageEditorDto>;

public sealed class SaveHomepageCommandValidator : AbstractValidator<SaveHomepageCommand>
{
    public SaveHomepageCommandValidator()
    {
        RuleFor(c => c.Sections)
            .Must(sections => sections is not null
                              && sections.Count == HomepageRules.EditableSections.Count
                              && sections.Select(s => s.Type).Distinct().Count() == sections.Count
                              && sections.All(s => HomepageRules.EditableSections.Contains(s.Type)))
            .WithMessage("Indiquez chaque section de la page d'accueil une seule fois.")
            .OverridePropertyName("sections");

        RuleFor(c => c.Slides)
            .Must(slides => slides is null || slides.Count <= HomepageRules.MaxSlides)
            .WithMessage($"{HomepageRules.MaxSlides} diapositives au maximum.")
            .OverridePropertyName("slides");

        RuleFor(c => c.Slides).Custom((slides, context) =>
        {
            if (slides is null)
            {
                return;
            }

            for (var index = 0; index < slides.Count; index++)
            {
                var slide = slides[index];
                var field = $"slides[{index}]";

                if (slide is null || slide.AllImageIds().Any(id => id <= 0))
                {
                    context.AddFailure(new ValidationFailure($"{field}.image", "Choisissez une image pour cette diapositive."));
                    continue;
                }

                var imageIds = slide.AllImageIds();
                if (imageIds.Count > HomepageRules.MaxImagesPerSlide)
                {
                    context.AddFailure(new ValidationFailure($"{field}.image",
                        $"Un collage a {HomepageRules.MaxImagesPerSlide} images au maximum."));
                }
                else if (imageIds.Distinct().Count() != imageIds.Count)
                {
                    context.AddFailure(new ValidationFailure($"{field}.image", "Choisissez des images différentes pour le collage."));
                }

                if (slide.ImageFocus is { } focus && !Enum.IsDefined(focus))
                {
                    context.AddFailure(new ValidationFailure($"{field}.imageFocus", "Partie de l'image inconnue."));
                }

                if (slide.TextPosition is { } position && !Enum.IsDefined(position))
                {
                    context.AddFailure(new ValidationFailure($"{field}.textPosition", "Position du texte inconnue."));
                }

                if (slide.Title?.Trim().Length > HomepageRules.SlideTitleMaxLength)
                {
                    context.AddFailure(new ValidationFailure($"{field}.title",
                        $"Le titre est trop long ({HomepageRules.SlideTitleMaxLength} caractères maximum)."));
                }

                if (slide.Text?.Trim().Length > HomepageRules.SlideTextMaxLength)
                {
                    context.AddFailure(new ValidationFailure($"{field}.text",
                        $"Le texte est trop long ({HomepageRules.SlideTextMaxLength} caractères maximum)."));
                }

                if (slide.ButtonLabel?.Trim().Length > HomepageRules.ButtonLabelMaxLength)
                {
                    context.AddFailure(new ValidationFailure($"{field}.buttonLabel",
                        $"Le texte du bouton est trop long ({HomepageRules.ButtonLabelMaxLength} caractères maximum)."));
                }

                var hasButton = !string.IsNullOrWhiteSpace(slide.ButtonLabel);
                var hasLink = slide.LinkType is not null || slide.LinkCategoryId is not null || slide.LinkProductId is not null;

                if (!hasButton && hasLink)
                {
                    context.AddFailure(new ValidationFailure($"{field}.buttonLabel", "Écrivez le texte du bouton."));
                }
                else if (hasButton)
                {
                    try
                    {
                        HomepageSlide.EnsureValidLink(slide.LinkType, slide.LinkCategoryId, slide.LinkProductId);
                    }
                    catch (DomainException ex)
                    {
                        context.AddFailure(new ValidationFailure($"{field}.link", ex.Message));
                    }
                }
            }
        });

        RuleFor(c => c.FeaturedProductIds)
            .Cascade(CascadeMode.Stop)
            .Must(ids => ids is null || ids.Count <= HomepageRules.MaxFeaturedProducts)
            .WithMessage($"{HomepageRules.MaxFeaturedProducts} produits vedettes au maximum.")
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count)
            .WithMessage("Un produit ne peut être choisi qu'une seule fois.")
            .OverridePropertyName("featuredProducts");
    }
}

public sealed class SaveHomepageCommandHandler : IRequestHandler<SaveHomepageCommand, HomepageEditorDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly IFileStorage _storage;
    private readonly AuditTrail _audit;
    private readonly TimeProvider _time;
    private readonly ILogger<SaveHomepageCommandHandler> _logger;

    public SaveHomepageCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, IFileStorage storage, AuditTrail audit,
        TimeProvider time, ILogger<SaveHomepageCommandHandler> logger)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _storage = storage;
        _audit = audit;
        _time = time;
        _logger = logger;
    }

    public async Task<HomepageEditorDto> Handle(SaveHomepageCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;
        var slides = request.Slides ?? [];
        var featuredIds = request.FeaturedProductIds ?? [];

        var filesToDelete = await _context.ExecuteInTransactionAsync(async () =>
        {
            // One save at a time per shop: two editors publishing together cannot mix their pages.
            await _context.AcquireShopLockAsync(ShopLock.Homepage, cancellationToken);

            var images = await CheckReferencesAsync(slides, featuredIds, cancellationToken);

            var previouslyUsed = await HomepageSupport.UsedImageIdsAsync(_context, cancellationToken);

            // The whole page is replaced (deleted first, so the "one row per section" index never sees two rows).
            await _context.HomepageSections.ExecuteDeleteAsync(cancellationToken);
            await _context.HomepageSlides.ExecuteDeleteAsync(cancellationToken);
            await _context.HomepageFeaturedProducts.ExecuteDeleteAsync(cancellationToken);

            var sections = request.Sections.Select((s, index) => HomepageSection.Create(s.Type, index, s.IsVisible)).ToList();
            _context.HomepageSections.AddRange(sections);

            _context.HomepageSlides.AddRange(slides.Select((s, index) => HomepageSlide.Create(
                index, [.. s.AllImageIds().Select(id => images[id])], s.Title, s.Text, s.ButtonLabel, s.LinkType, s.LinkCategoryId, s.LinkProductId,
                s.TextPosition ?? HomepageTextPosition.Left, s.ImageFocus ?? HomepageImageFocus.Center)));

            _context.HomepageFeaturedProducts.AddRange(featuredIds.Select((productId, index) => HomepageFeaturedProduct.Create(productId, index)));

            var unused = await HomepageSupport.UnusedImagesAsync(
                _context, [.. images.Keys], previouslyUsed, _time.GetUtcNow(), cancellationToken);
            _context.HomepageImages.RemoveRange(unused);

            // Publishing puts the merchant's own page online again (it may have been switched to the automatic page).
            var store = await _context.Stores.FirstAsync(s => s.Id == storeId, cancellationToken);
            store.UseAutomaticHomepage(false);

            _audit.Add(new AuditEntry(AuditActions.HomepageUpdated, _user.Id, UserName: null, IpAddress: null, storeId,
                EntityType: "Homepage", EntityId: storeId.ToString(CultureInfo.InvariantCulture),
                NewValues: AuditTrail.Details(new
                {
                    sections = sections.Select(s => s.Type.ToString()).ToArray(),
                    hiddenSections = sections.Where(s => !s.IsVisible).Select(s => s.Type.ToString()).ToArray(),
                    slides = slides.Count,
                    featuredProducts = featuredIds,
                })));

            await _context.SaveChangesAsync(cancellationToken);

            return unused.SelectMany(i => new[] { i.StorageKey, i.ThumbnailKey }).ToList();
        }, cancellationToken);

        // Only once the database no longer points to them.
        await ProductImageRules.DeleteFilesQuietlyAsync(_storage, _logger, filesToDelete);

        return await HomepageEditorReader.ReadAsync(_context, _storage, storeId, cancellationToken);
    }

    /// <summary>
    /// Every image, category and product named by the page must belong to the current shop (tenant filter).
    /// Returns the slides' images by id.
    /// </summary>
    private async Task<Dictionary<int, HomepageImage>> CheckReferencesAsync(
        IReadOnlyList<HomepageSlideInput> slides, IReadOnlyList<int> featuredIds, CancellationToken cancellationToken)
    {
        var imageIds = slides.SelectMany(s => s.AllImageIds()).Distinct().ToList();
        var images = await _context.HomepageImages
            .Where(i => imageIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var categoryIds = slides.Where(s => s.LinkType == HomepageLinkType.Category).Select(s => s.LinkCategoryId!.Value).ToList();
        var existingCategories = await _context.Categories
            .Where(c => categoryIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var productIds = slides.Where(s => s.LinkType == HomepageLinkType.Product).Select(s => s.LinkProductId!.Value)
            .Concat(featuredIds)
            .Distinct()
            .ToList();
        var existingProducts = await _context.Products
            .Where(p => productIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        var failures = new List<ValidationFailure>();
        for (var index = 0; index < slides.Count; index++)
        {
            var slide = slides[index];
            if (slide.AllImageIds().Any(id => !images.ContainsKey(id)))
            {
                failures.Add(new ValidationFailure($"slides[{index}].image", "Cette image est introuvable : ajoutez-la à nouveau."));
            }

            if (slide.LinkType == HomepageLinkType.Category && !existingCategories.Contains(slide.LinkCategoryId!.Value))
            {
                failures.Add(new ValidationFailure($"slides[{index}].link", "Cette catégorie n'existe plus."));
            }

            if (slide.LinkType == HomepageLinkType.Product && !existingProducts.Contains(slide.LinkProductId!.Value))
            {
                failures.Add(new ValidationFailure($"slides[{index}].link", "Ce produit n'existe plus."));
            }
        }

        if (featuredIds.Any(id => !existingProducts.Contains(id)))
        {
            failures.Add(new ValidationFailure("featuredProducts", "Un des produits choisis n'existe plus."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return images;
    }
}

// ─── Automatic page on / off ─────────────────────────────────────────────────────────────────────────

/// <summary>
/// Switches the storefront between the automatic home page (D23) and the merchant's own published page (D55). The own
/// page is kept either way, so the merchant can switch back at any time. Only a shop that published its own page can
/// switch (otherwise the automatic page is already shown).
/// </summary>
public sealed record SetAutomaticHomepageCommand(bool Enabled) : IRequest<HomepageEditorDto>;

public sealed class SetAutomaticHomepageCommandHandler : IRequestHandler<SetAutomaticHomepageCommand, HomepageEditorDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;
    private readonly IFileStorage _storage;
    private readonly AuditTrail _audit;

    public SetAutomaticHomepageCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IUser user, IFileStorage storage, AuditTrail audit)
    {
        _context = context;
        _tenant = tenant;
        _user = user;
        _storage = storage;
        _audit = audit;
    }

    public async Task<HomepageEditorDto> Handle(SetAutomaticHomepageCommand request, CancellationToken cancellationToken)
    {
        var storeId = _tenant.RequiredStoreId;

        await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.AcquireShopLockAsync(ShopLock.Homepage, cancellationToken);

            if (request.Enabled && !await _context.HomepageSections.AnyAsync(cancellationToken))
            {
                throw new DomainException("Votre boutique affiche déjà la page automatique : publiez d'abord votre propre page.");
            }

            // Stores is a platform table: the shop is selected explicitly by the server-side tenant id.
            var store = await _context.Stores.FirstAsync(s => s.Id == storeId, cancellationToken);
            if (store.UsesAutomaticHomepage == request.Enabled)
            {
                return false;
            }

            store.UseAutomaticHomepage(request.Enabled);
            _audit.Add(new AuditEntry(
                request.Enabled ? AuditActions.HomepageAutomaticEnabled : AuditActions.HomepageAutomaticDisabled,
                _user.Id, UserName: null, IpAddress: null, storeId,
                EntityType: "Homepage", EntityId: storeId.ToString(CultureInfo.InvariantCulture)));
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

        return await HomepageEditorReader.ReadAsync(_context, _storage, storeId, cancellationToken);
    }
}
