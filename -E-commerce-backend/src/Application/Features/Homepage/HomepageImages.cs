using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Homepage;

// ─── Upload ──────────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Uploads a banner image for the slider (US-072, D55), before the page is published so the editor can preview it.
/// Same checks as product photos (JPG or PNG by content, 5 MB, 40 megapixels); the image is reduced to 1920 px with a
/// 480 px copy for the editor. Images no saved slide uses are deleted after a day, and a shop keeps 30 at most.
/// </summary>
public sealed record UploadHomepageImageCommand(string? FileName, byte[] Content) : IRequest<HomepageImageDto>;

public sealed class UploadHomepageImageCommandValidator : AbstractValidator<UploadHomepageImageCommand>
{
    public UploadHomepageImageCommandValidator()
    {
        RuleFor(c => c.Content)
            .Cascade(CascadeMode.Stop)
            .Must(content => content is { Length: > 0 }).WithMessage(ProductImageMessages.Missing)
            .Must(content => content.Length <= CatalogueRules.MaxImageBytes).WithMessage(ProductImageMessages.TooLarge)
            .Must(content => ImageSignature.Detect(content) is not null).WithMessage(ProductImageMessages.WrongFormat)
            .OverridePropertyName("file");
    }
}

public sealed class UploadHomepageImageCommandHandler : IRequestHandler<UploadHomepageImageCommand, HomepageImageDto>
{
    private static readonly ImageProcessingOptions Processing = new(
        HomepageRules.SlideImageMaxDimension, HomepageRules.SlideThumbnailMaxDimension, CatalogueRules.MaxImagePixels);

    private readonly IImageProcessor _processor;
    private readonly ITenantContext _tenant;
    private readonly HomepageImageStore _images;

    public UploadHomepageImageCommandHandler(IImageProcessor processor, ITenantContext tenant, HomepageImageStore images)
    {
        _processor = processor;
        _tenant = tenant;
        _images = images;
    }

    public async Task<HomepageImageDto> Handle(UploadHomepageImageCommand request, CancellationToken cancellationToken)
    {
        var processed = _processor.Process(request.Content, Processing);
        if (processed.Image is not { } image)
        {
            throw FieldErrors.For("file", processed.Error == ImageProcessingError.TooManyPixels
                ? ProductImageMessages.TooManyPixels
                : ProductImageMessages.NotAnImage);
        }

        var (imageKey, thumbnailKey) = HomepageSupport.NewKeys(_tenant.RequiredStoreId, image.Extension);
        var entity = HomepageImage.Create(
            imageKey, thumbnailKey, image.ContentType, image.Width, image.Height, image.Content.LongLength, request.FileName);

        return await _images.AddAsync(entity, image.Content, image.Thumbnail, cancellationToken);
    }
}

// ─── Copy of a product photo (collage) ───────────────────────────────────────────────────────────────

/// <summary>
/// Makes a banner image from the primary photo of a product of the shop (collage, D55). The files are copied, so the
/// slide keeps its image if the product changes later. Picking the same photo again returns the same copy.
/// 404 when the product is not in the current shop; 400 when it has no photo.
/// </summary>
public sealed record CopyProductPhotoToHomepageCommand(int ProductId) : IRequest<HomepageImageDto>;

public sealed class CopyProductPhotoToHomepageCommandHandler : IRequestHandler<CopyProductPhotoToHomepageCommand, HomepageImageDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IFileStorage _storage;
    private readonly HomepageImageStore _images;

    public CopyProductPhotoToHomepageCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IFileStorage storage, HomepageImageStore images)
    {
        _context = context;
        _tenant = tenant;
        _storage = storage;
        _images = images;
    }

    public async Task<HomepageImageDto> Handle(CopyProductPhotoToHomepageCommand request, CancellationToken cancellationToken)
    {
        // Tenant filter: a product of another shop is "not found".
        if (!await _context.Products.AnyAsync(p => p.Id == request.ProductId, cancellationToken))
        {
            throw ProductRules.NotFound();
        }

        var photo = await _context.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == request.ProductId)
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("Ce produit n'a pas encore de photo.");

        var existing = await _context.HomepageImages
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.SourceProductImageId == photo.Id, cancellationToken);
        if (existing is not null)
        {
            return HomepageSupport.ToDto(existing, _storage);
        }

        var content = await _storage.ReadAsync(photo.StorageKey, cancellationToken);
        var thumbnail = await _storage.ReadAsync(photo.ThumbnailKey, cancellationToken);
        if (content is null || thumbnail is null)
        {
            throw new DomainException("La photo de ce produit est introuvable : ajoutez-la à nouveau sur la fiche produit.");
        }

        var extension = Path.GetExtension(photo.StorageKey);
        var (imageKey, thumbnailKey) = HomepageSupport.NewKeys(_tenant.RequiredStoreId, extension);
        var entity = HomepageImage.CopyOfProductPhoto(
            photo.Id, imageKey, thumbnailKey, photo.ContentType, photo.Width, photo.Height, content.LongLength,
            photo.OriginalFileName);

        return await _images.AddAsync(entity, content, thumbnail, cancellationToken);
    }
}

// ─── Shared saving ───────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Saves a new banner image: files first, then its row, under the shop's home page lock; cleans old unused images and
/// keeps the shop under <see cref="HomepageRules.MaxStoredImages"/>. Nothing is half-saved.
/// </summary>
public sealed class HomepageImageStore
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly TimeProvider _time;
    private readonly ILogger<HomepageImageStore> _logger;

    public HomepageImageStore(IApplicationDbContext context, IFileStorage storage, TimeProvider time, ILogger<HomepageImageStore> logger)
    {
        _context = context;
        _storage = storage;
        _time = time;
        _logger = logger;
    }

    public async Task<HomepageImageDto> AddAsync(
        HomepageImage entity, byte[] content, byte[] thumbnail, CancellationToken cancellationToken)
    {
        List<string> filesToDelete;
        try
        {
            await _storage.SaveAsync(entity.StorageKey, content, cancellationToken);
            await _storage.SaveAsync(entity.ThumbnailKey, thumbnail, cancellationToken);

            filesToDelete = await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AcquireShopLockAsync(ShopLock.Homepage, cancellationToken);

                // Old uploads never used in a published slide are cleaned first.
                var used = await HomepageSupport.UsedImageIdsAsync(_context, cancellationToken);
                var unused = await HomepageSupport.UnusedImagesAsync(_context, used, [], _time.GetUtcNow(), cancellationToken);
                _context.HomepageImages.RemoveRange(unused);

                var kept = await _context.HomepageImages.CountAsync(cancellationToken) - unused.Count;
                if (kept >= HomepageRules.MaxStoredImages)
                {
                    throw new DomainException(
                        $"Vous avez déjà {HomepageRules.MaxStoredImages} images de bannière. Publiez votre page d'accueil " +
                        "ou réessayez demain : les images non utilisées sont supprimées après 24 heures.");
                }

                _context.HomepageImages.Add(entity);
                await _context.SaveChangesAsync(cancellationToken);

                return unused.SelectMany(i => new[] { i.StorageKey, i.ThumbnailKey }).ToList();
            }, cancellationToken);
        }
        catch
        {
            // Without its database row, the new files are removed again.
            await ProductImageRules.DeleteFilesQuietlyAsync(_storage, _logger, [entity.StorageKey, entity.ThumbnailKey]);
            throw;
        }

        await ProductImageRules.DeleteFilesQuietlyAsync(_storage, _logger, filesToDelete);

        return HomepageSupport.ToDto(entity, _storage);
    }
}
