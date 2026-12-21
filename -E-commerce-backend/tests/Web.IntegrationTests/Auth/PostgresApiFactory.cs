using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CleanArchitecture.Web.IntegrationTests.Auth;

/// <summary>
/// The real Web API in memory, connected to the PostgreSQL TEST database, with captured email/SMS
/// (nothing is sent), a clock the tests can move forward, and uploaded images kept in a temporary folder.
/// </summary>
public sealed class PostgresApiFactory : WebApplicationFactory<Program>
{
    public PostgresApiFactory(string connectionString)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__E-commerceDB", connectionString);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", TestWebApplicationFactory.JwtSigningKey);
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitLimit", "100000");
        Environment.SetEnvironmentVariable("RateLimiting__VisitPermitLimit", "100000");
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", TestWebApplicationFactory.AllowedOrigin);
        Environment.SetEnvironmentVariable("App__FrontendBaseUrl", "http://app.test");
        Environment.SetEnvironmentVariable("Storage__Local__RootPath", MediaRoot);
        // Storefront requests are recognised by their host: "<shop>.localhost" (Phase 4).
        Environment.SetEnvironmentVariable("Tenancy__RootDomains__0", "localhost");
        // No background sending: the tests run the notification outbox themselves (Phase 5, D32).
        Environment.SetEnvironmentVariable("Notifications__DispatchIntervalSeconds", "0");
        // No hourly subscription task either: the tests run it themselves (Phase 6, D44).
        Environment.SetEnvironmentVariable("Subscriptions__CheckIntervalMinutes", "0");
        // No background writing of the system logs: the tests write them on demand (Phase 6, D48).
        Environment.SetEnvironmentVariable("SystemLogs__FlushIntervalSeconds", "0");
    }

    /// <summary>Temporary folder of this test run's uploaded images (never the developer's media folder).</summary>
    public string MediaRoot { get; } = Path.Combine(Path.GetTempPath(), "tunishop-tests", $"media-{Guid.NewGuid():N}");

    public CapturingMessageSender Messages { get; } = new();

    public TestTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<IEmailSender>(Messages);
            services.AddSingleton<ISmsSender>(Messages);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // Only the folder this factory created (a random name under the system's temporary folder).
        if (disposing && Directory.Exists(MediaRoot))
        {
            try
            {
                Directory.Delete(MediaRoot, recursive: true);
            }
            catch (IOException)
            {
                // A file still in use: the system cleans its temporary folder later.
            }
        }
    }
}
