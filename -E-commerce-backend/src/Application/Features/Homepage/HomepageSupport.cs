using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Features.Homepage;

internal static class HomepageSupport
{
    public static HomepageImageDto ToDto(HomepageImage image, IFileStorage storage) => new(
        image.Id, storage.GetPublicUrl(image.StorageKey), storage.GetPublicUrl(image.ThumbnailKey), image.Width, image.Height);

    public static HomepageLinkDto? LinkOf(HomepageSlide slide) =>
        slide.LinkType is { } type ? new HomepageLinkDto(type, slide.LinkCategoryId, slide.LinkProductId) : null;

    /// <summary>
    /// Storage keys of a new banner image, built only from server-side values (shop, random id): the uploaded
    /// file's name never becomes part of a path.
    /// </summary>
    public static (string Image, string Thumbnail) NewKeys(int storeId, string extension)
    {
        var id = Guid.NewGuid().ToString("N");
        var folder = $"stores/{storeId}/homepage";
        return ($"{folder}/{id}{extension}", $"{folder}/{id}_thumb{extension}");
    }

    /// <summary>The saved sections of the current shop in page order, or the automatic layout (D23) when none.</summary>
    public static async Task<(bool IsCustomized, IReadOnlyList<HomepageSection> Sections)> SectionsAsync(
        IApplicationDbContext context, CancellationToken cancellationToken)
    {
        var saved = await context.HomepageSections
            .AsNoTracking()
            .OrderBy(s => s.Position)
            .ToListAsync(cancellationToken);

        if (saved.Count > 0)
        {
            return (true, saved);
        }

        var automatic = HomepageRules.DefaultLayout
            .Select((s, index) => HomepageSection.Create(s.Type, index, s.IsVisible))
            .ToList();

        return (false, automatic);
    }

    /// <summary>Every banner image used by the saved slides (first, second and third images).</summary>
    public static async Task<List<int>> UsedImageIdsAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        var slides = await context.HomepageSlides
            .Select(s => new { s.ImageId, s.Image2Id, s.Image3Id })
            .ToListAsync(cancellationToken);

        return slides
            .SelectMany(s => new int?[] { s.ImageId, s.Image2Id, s.Image3Id })
            .OfType<int>()
            .Distinct()
            .ToList();
    }

    /// <summary>True when the shop shows the automatic page although it published its own (D55).</summary>
    public static Task<bool> UsesAutomaticPageAsync(IApplicationDbContext context, int storeId, CancellationToken cancellationToken) =>
        // Stores is a platform table: the shop is selected explicitly by the server-side tenant id.
        context.Stores
            .Where(s => s.Id == storeId)
            .Select(s => s.UsesAutomaticHomepage)
            .FirstAsync(cancellationToken);

    /// <summary>
    /// Banner images that are no longer needed: not used by <paramref name="keptImageIds"/> and either used before
    /// (<paramref name="previouslyUsedIds"/>, the merchant removed the slide) or uploaded more than a day ago and
    /// never saved in a slide.
    /// </summary>
    public static async Task<List<HomepageImage>> UnusedImagesAsync(
        IApplicationDbContext context, List<int> keptImageIds, List<int> previouslyUsedIds,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var uploadedBefore = now - HomepageRules.UnusedImageLifetime;

        return await context.HomepageImages
            .Where(i => !keptImageIds.Contains(i.Id))
            .Where(i => previouslyUsedIds.Contains(i.Id) || i.Created < uploadedBefore)
            .ToListAsync(cancellationToken);
    }
}
