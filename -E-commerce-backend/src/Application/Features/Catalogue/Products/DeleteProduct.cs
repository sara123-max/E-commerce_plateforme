using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Catalogue.Images;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Catalogue.Products;

/// <summary>
/// Deletes a product with its variants, images and stock history (database cascade), then its image files.
/// Orders do not exist yet; once they do (Phase 5), a product that was sold will be deactivated instead of deleted.
/// </summary>
public sealed record DeleteProductCommand(int Id) : IRequest;

public sealed class DeleteProductCommandHandler : IRequestHandler<DeleteProductCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IFileStorage _storage;
    private readonly ILogger<DeleteProductCommandHandler> _logger;

    public DeleteProductCommandHandler(IApplicationDbContext context, IFileStorage storage, ILogger<DeleteProductCommandHandler> logger)
    {
        _context = context;
        _storage = storage;
        _logger = logger;
    }

    public async Task Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
                      ?? throw ProductRules.NotFound();

        // Read before the delete: afterwards the rows (and so the file keys) are gone.
        var files = await _context.ProductImages
            .Where(i => i.ProductId == product.Id)
            .Select(i => new { i.StorageKey, i.ThumbnailKey })
            .ToListAsync(cancellationToken);

        _context.Products.Remove(product);
        await _context.SaveChangesAsync(cancellationToken);

        // Only after the database delete succeeded: a failed delete keeps every image visible.
        await ProductImageRules.DeleteFilesQuietlyAsync(
            _storage, _logger, files.SelectMany(f => new[] { f.StorageKey, f.ThumbnailKey }));
    }
}
