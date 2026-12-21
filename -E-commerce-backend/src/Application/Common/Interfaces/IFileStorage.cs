namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Where uploaded files (product images) are kept — never in the database. Development and the first
/// deployments use a local folder; a cloud storage (S3, Azure Blob…) can replace it without touching
/// the features. Keys are always built by the server ("stores/12/products/40/…jpg"), never taken from the request.
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves <paramref name="content"/> under <paramref name="key"/> (the key must not exist yet).</summary>
    Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken);

    /// <summary>The file's content, or null when it does not exist (e.g. to copy a product photo, D55).</summary>
    Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Deletes the file. Does nothing when it does not exist.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Address of the file for browsers: "/media/{key}" (relative to the API) or, when Storage:PublicBaseUrl
    /// is configured, an absolute address (e.g. a CDN).
    /// </summary>
    string GetPublicUrl(string key);
}
