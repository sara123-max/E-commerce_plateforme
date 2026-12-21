using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CleanArchitecture.Web.IntegrationTests;

/// <summary>
/// Starts the real Web API in memory (no network, no browser) in the "Testing" environment.
/// The tests in this project do not touch the database: the connection string below is only
/// needed because the application refuses to start without one. Tests that need PostgreSQL
/// (e.g. tenant isolation in Phase 1) will add a dedicated test database.
/// </summary>
public sealed class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "http://localhost:5173";
    public const string AllowedWildcardOrigin = "http://*.localhost:5173";

    /// <summary>Test-only JWT signing key (never used outside tests).</summary>
    public const string JwtSigningKey = "test-only-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz";

    public TestWebApplicationFactory()
    {
        // Environment variables are read by WebApplication.CreateBuilder before Program.cs
        // registers its services, so they are the most reliable way to inject test settings.
        Environment.SetEnvironmentVariable("ConnectionStrings__E-commerceDB",
            "Host=localhost;Port=5432;Database=tunishop_tests_not_used;Username=test;Password=test");
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", AllowedOrigin);
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__1", AllowedWildcardOrigin);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", JwtSigningKey);
        // No database here: the notification worker must not run (Phase 5, D32).
        Environment.SetEnvironmentVariable("Notifications__DispatchIntervalSeconds", "0");
        // No hourly subscription task either: the tests run it themselves (Phase 6, D44).
        Environment.SetEnvironmentVariable("Subscriptions__CheckIntervalMinutes", "0");
        // No background writing of the system logs: the tests write them on demand (Phase 6, D48).
        Environment.SetEnvironmentVariable("SystemLogs__FlushIntervalSeconds", "0");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}
