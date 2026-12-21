using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Media;

/// <summary>Settings "Storage" of appsettings.json.</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// Empty: files are addressed as "/media/{key}" on the API itself. Otherwise the absolute base address
    /// of the files (e.g. a CDN: "https://cdn.tunishop.tn/media").
    /// </summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    public LocalStorageOptions Local { get; set; } = new();
}

public sealed class LocalStorageOptions
{
    /// <summary>Folder of the uploaded files. A relative path is relative to the Web project (content root).</summary>
    public string RootPath { get; set; } = "media";
}

/// <summary>
/// Files kept in a folder of the server, served by the API under <see cref="RequestPath"/>.
/// Suits development and a single server; with several servers, a shared cloud storage will replace it.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    public const string RequestPath = "/media";

    private readonly string _publicBaseUrl;

    public LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var configured = string.IsNullOrWhiteSpace(options.Value.Local.RootPath) ? "media" : options.Value.Local.RootPath;
        RootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured)));
        Directory.CreateDirectory(RootPath);

        _publicBaseUrl = string.IsNullOrWhiteSpace(options.Value.PublicBaseUrl)
            ? RequestPath
            : options.Value.PublicBaseUrl.TrimEnd('/');
    }

    /// <summary>Absolute path of the folder (created at start-up).</summary>
    public string RootPath { get; }

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // CreateNew: an existing file is never overwritten.
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await file.WriteAsync(content, cancellationToken);
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = PathOf(key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        File.Delete(PathOf(key)); // no error when the file does not exist
        return Task.CompletedTask;
    }

    public string GetPublicUrl(string key)
    {
        PathOf(key); // same checks: only well-formed keys become addresses
        return $"{_publicBaseUrl}/{key}";
    }

    /// <summary>
    /// Keys are built by the server, but they are still checked: relative segments only, letters, digits,
    /// '-', '_', '.', and the resulting path must stay inside <see cref="RootPath"/>.
    /// </summary>
    private string PathOf(string key)
    {
        if (string.IsNullOrWhiteSpace(key)
            || key.StartsWith('/')
            || key.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."
                                             || !segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
        {
            throw new ArgumentException("Invalid storage key.", nameof(key));
        }

        var path = Path.GetFullPath(Path.Combine(RootPath, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(RootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid storage key.", nameof(key));
        }

        return path;
    }
}
