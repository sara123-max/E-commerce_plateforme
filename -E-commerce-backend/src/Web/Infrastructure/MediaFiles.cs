using CleanArchitecture.Infrastructure.Media;
using Microsoft.Extensions.FileProviders;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>Serves the uploaded product images under /media (local storage).</summary>
public static class MediaFiles
{
    public static void UseMediaFiles(this WebApplication app)
    {
        var storage = app.Services.GetRequiredService<LocalFileStorage>();

        app.UseStaticFiles(new StaticFileOptions
        {
            RequestPath = LocalFileStorage.RequestPath,
            FileProvider = new PhysicalFileProvider(storage.RootPath),
            // Only known types (.jpg, .png) are served; anything else answers 404.
            ServeUnknownFileTypes = false,
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                // A file never changes (a new image gets a new name), so browsers may keep it for a year.
                headers.CacheControl = "public,max-age=31536000,immutable";
                headers.XContentTypeOptions = "nosniff";
            },
        });
    }
}
