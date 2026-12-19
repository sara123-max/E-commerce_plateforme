using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Catalogue.Images;

// ─── Gallery of a product ────────────────────────────────────────────────────────────────────────────

/// <summary>The images of a product, in gallery order. 404 when the product is not in the current shop.</summary>
public sealed record GetProductImagesQuery(int ProductId) : IRequest<IReadOnlyList<ProductImageDto>>;

public sealed class GetProductImagesQueryHandler : IRequestHandler<GetProductImagesQuery, IReadOnlyList<ProductImageDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public GetProductImagesQueryHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<IReadOnlyList<ProductImageDto>> Handle(GetProductImagesQuery request, CancellationToken cancellationToken)
    {
        if (!await _context.Products.AnyAsync(p => p.Id == request.ProductId, cancellationToken))
        {
            throw ProductRules.NotFound();
        }

        var images = await _context.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == request.ProductId)
            .ToListAsync(cancellationToken);

        return ProductImageRules.ToDtos(images, _storage);
    }
}

// ─── Upload ──────────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Adds an image to a product (US-018): JPG or PNG, 5 MB at most, 10 images per product. The image is
/// reduced to 1600 px and a 400 px thumbnail is made. The first image of a product becomes its primary image.
/// </summary>
public sealed record UploadProductImageCommand(int ProductId, string? FileName, byte[] Content) : IRequest<ProductImageDto>;

public sealed class UploadProductImageCommandValidator : AbstractValidator<UploadProductImageCommand>
{
    public UploadProductImageCommandValidator()
    {
        RuleFor(c => c.Content)
            .Cascade(CascadeMode.Stop)
            .Must(content => content is { Length: > 0 }).WithMessage(ProductImageMessages.Missing)
            .Must(content => content.Length <= CatalogueRules.MaxImageBytes).WithMessage(ProductImageMessages.TooLarge)
            .Must(content => ImageSignature.Detect(content) is not null).WithMessage(ProductImageMessages.WrongFormat)
            .OverridePropertyName("file");
    }
}

public sealed class UploadProductImageCommandHandler : IRequestHandler<UploadProductImageCommand, ProductImageDto>
{
    private static readonly ImageProcessingOptions Processing = new(
        CatalogueRules.ImageMaxDimension, CatalogueRules.ThumbnailMaxDimension, CatalogueRules.MaxImagePixels);

    private readonly IApplicationDbContext _context;
    private readonly ITenantContext _tenant;
    private readonly IFileStorage _storage;
    private readonly IImageProcessor _processor;
    private readonly ILogger<UploadProductImageCommandHandler> _logger;

    public UploadProductImageCommandHandler(
        IApplicationDbContext context, ITenantContext tenant, IFileStorage storage, IImageProcessor processor,
        ILogger<UploadProductImageCommandHandler> logger)
    {
        _context = context;
        _tenant = tenant;
        _storage = storage;
        _processor = processor;
        _logger = logger;
    }

    public async Task<ProductImageDto> Handle(UploadProductImageCommand request, CancellationToken cancellationToken)
    {
        // Tenant filter: a product of another shop is "not found".
        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
                      ?? throw ProductRules.NotFound();

        var gallery = await _context.ProductImages
            .Where(i => i.ProductId == product.Id)
            .Select(i => new { i.SortOrder, i.IsPrimary })
            .ToListAsync(cancellationToken);

        if (gallery.Count >= CatalogueRules.MaxImagesPerProduct)
        {
            throw new DomainException(
                $"Ce produit a déjà {CatalogueRules.MaxImagesPerProduct} images (maximum). Supprimez-en une pour en ajouter une autre.");
        }

        var processed = _processor.Process(request.Content, Processing);
        if (processed.Image is not { } image)
        {
            throw FieldErrors.For("file", processed.Error == ImageProcessingError.TooManyPixels
                ? ProductImageMessages.TooManyPixels
                : ProductImageMessages.NotAnImage);
        }

        var (imageKey, thumbnailKey) = ProductImageRules.NewKeys(_tenant.RequiredStoreId, product.Id, image.Extension);

        var entity = ProductImage.Create(
            product, imageKey, thumbnailKey, image.ContentType, image.Width, image.Height, image.Content.LongLength,
            request.FileName ?? string.Empty,
            sortOrder: gallery.Count == 0 ? 0 : gallery.Max(i => i.SortOrder) + 1);

        if (!gallery.Any(i => i.IsPrimary))
        {
            entity.MarkPrimary();
        }

        try
        {
            await _storage.SaveAsync(imageKey, image.Content, cancellationToken);
            await _storage.SaveAsync(thumbnailKey, image.Thumbnail, cancellationToken);

            _context.ProductImages.Add(entity);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) when (entity.IsPrimary)
            {
                // Two first images uploaded at the same moment: the unique index keeps one primary image,
                // this one is kept as a normal image.
                entity.UnmarkPrimary();
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch
        {
            // Nothing is half-saved: without its database row, the files are removed again.
            await ProductImageRules.DeleteFilesQuietlyAsync(_storage, _logger, [imageKey, thumbnailKey]);
            throw;
        }

        return ProductImageRules.ToDto(entity, _storage);
    }
}

// ─── Primary image ───────────────────────────────────────────────────────────────────────────────────

/// <summary>Makes an image the primary image of its product (the one shown in lists and on the shop).</summary>
public sealed record SetPrimaryProductImageCommand(int ProductId, int ImageId) : IRequest<IReadOnlyList<ProductImageDto>>;

public sealed class SetPrimaryProductImageCommandHandler : IRequestHandler<SetPrimaryProductImageCommand, IReadOnlyList<ProductImageDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public SetPrimaryProductImageCommandHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<IReadOnlyList<ProductImageDto>> Handle(SetPrimaryProductImageCommand request, CancellationToken cancellationToken)
    {
        if (!await _context.ProductImages.AnyAsync(i => i.Id == request.ImageId && i.ProductId == request.ProductId, cancellationToken))
        {
            throw ProductImageRules.NotFound();
        }

        // Two statements in one transaction: PostgreSQL checks the "one primary image" index row by row,
        // so the old primary image is cleared before the new one is set.
        await _context.ExecuteInTransactionAsync(async () =>
        {
            await _context.ProductImages
                .Where(i => i.ProductId == request.ProductId && i.IsPrimary && i.Id != request.ImageId)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsPrimary, false), cancellationToken);

            return await _context.ProductImages
                .Where(i => i.Id == request.ImageId && i.ProductId == request.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsPrimary, true), cancellationToken);
        }, cancellationToken);

        var images = await _context.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == request.ProductId)
            .ToListAsync(cancellationToken);

        return ProductImageRules.ToDtos(images, _storage);
    }
}

// ─── Order ───────────────────────────────────────────────────────────────────────────────────────────

/// <summary>New gallery order: every image id of the product, each once, in the wanted order.</summary>
public sealed record ReorderProductImagesCommand(int ProductId, IReadOnlyList<int> ImageIds) : IRequest<IReadOnlyList<ProductImageDto>>;

public sealed class ReorderProductImagesCommandValidator : AbstractValidator<ReorderProductImagesCommand>
{
    public ReorderProductImagesCommandValidator()
    {
        RuleFor(c => c.ImageIds)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Indiquez l'ordre des images.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Une image apparaît plusieurs fois.")
            .OverridePropertyName("imageIds");
    }
}

public sealed class ReorderProductImagesCommandHandler : IRequestHandler<ReorderProductImagesCommand, IReadOnlyList<ProductImageDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;

    public ReorderProductImagesCommandHandler(IApplicationDbContext context, IFileStorage storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<IReadOnlyList<ProductImageDto>> Handle(ReorderProductImagesCommand request, CancellationToken cancellationToken)
    {
        if (!await _context.Products.AnyAsync(p => p.Id == request.ProductId, cancellationToken))
        {
            throw ProductRules.NotFound();
        }

        var images = await _context.ProductImages
            .Where(i => i.ProductId == request.ProductId)
            .ToListAsync(cancellationToken);

        if (images.Count != request.ImageIds.Count || images.Any(i => !request.ImageIds.Contains(i.Id)))
        {
            throw FieldErrors.For("imageIds", "La liste doit contenir chaque image du produit, une seule fois.");
        }

        var position = request.ImageIds.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        foreach (var image in images)
        {
            image.MoveTo(position[image.Id]);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return ProductImageRules.ToDtos(images, _storage);
    }
}

// ─── Removal ─────────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Removes an image and its files. When it was the primary image, the next image of the gallery becomes primary.
/// </summary>
public sealed record DeleteProductImageCommand(int ProductId, int ImageId) : IRequest;

public sealed class DeleteProductImageCommandHandler : IRequestHandler<DeleteProductImageCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly ILogger<DeleteProductImageCommandHandler> _logger;

    public DeleteProductImageCommandHandler(
        IApplicationDbContext context, IFileStorage storage, ILogger<DeleteProductImageCommandHandler> logger)
    {
        _context = context;
        _storage = storage;
        _logger = logger;
    }

    public async Task Handle(DeleteProductImageCommand request, CancellationToken cancellationToken)
    {
        var image = await _context.ProductImages
                        .FirstOrDefaultAsync(i => i.Id == request.ImageId && i.ProductId == request.ProductId, cancellationToken)
                    ?? throw ProductImageRules.NotFound();

        await _context.ExecuteInTransactionAsync(async () =>
        {
            _context.ProductImages.Remove(image);
            await _context.SaveChangesAsync(cancellationToken);

            if (image.IsPrimary)
            {
                var next = await _context.ProductImages
                    .Where(i => i.ProductId == request.ProductId)
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (next is not null)
                {
                    next.MarkPrimary();
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }

            return true;
        }, cancellationToken);

        await ProductImageRules.DeleteFilesQuietlyAsync(_storage, _logger, [image.StorageKey, image.ThumbnailKey]);
    }
}
