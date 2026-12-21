using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Monitoring;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Monitoring;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Platform monitoring and system logs (US-062, US-063, D47, D48): Super Admin only, real measures (null when not
/// measurable), per-shop counts that never mix shops, log filters, and no secret ever stored in a log line.
/// </summary>
public class MonitoringApiTests : SaasApiTestBase
{
    private async Task<MonitoringDto> MonitoringAsync(string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/admin/monitoring{query}", await AdminTokenAsync());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<MonitoringDto>(response);
    }

    private async Task<PagedResult<SystemLogDto>> LogsAsync(string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/admin/logs{query}", await AdminTokenAsync());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<SystemLogDto>>(response);
    }

    private static async Task AddLogAsync(DateTimeOffset at, LogLevel level, string message, int? storeId = null, string category = "Tests")
    {
        await using var db = CreateContext(storeId: null);
        db.SystemLogs.Add(new SystemLog(at, level.ToString(), (int)level, category, message, null, storeId, null));
        await db.SaveChangesAsync();
    }

    /// <summary>Forgets the lines queued by earlier tests (the queue lives as long as the factory).</summary>
    private void DrainQueue()
    {
        var queue = Factory.Services.GetRequiredService<SystemLogQueue>();
        while (queue.TryDequeue(out _))
        {
        }
    }

    [Test]
    public async Task Only_the_super_admin_can_read_monitoring_and_logs()
    {
        var shop = await MerchantAsync("fashion");

        foreach (var path in new[] { "/api/v1/admin/monitoring", "/api/v1/admin/logs" })
        {
            (await SendAsync(HttpMethod.Get, path, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await SendAsync(HttpMethod.Get, path, shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task Monitoring_counts_each_shop_separately_and_says_what_is_not_measured()
    {
        var (fashion, _, _, _) = await OrderedAsync(subdomain: "fashion");
        var shoes = await MerchantAsync("shoes");
        await CreateProductAsync(shoes.Token, "SA-01", "Sandale");
        await CreateProductAsync(shoes.Token, "SA-02", "Basket");

        var monitoring = await MonitoringAsync();

        monitoring.Process.ShouldSatisfyAllConditions(
            p => p.WorkingSetBytes.ShouldBeGreaterThan(0),
            p => p.ProcessorCount.ShouldBeGreaterThan(0),
            p => p.CpuUsagePercent.ShouldNotBeNull().ShouldBeInRange(0d, 100d));
        monitoring.DatabaseSizeBytes.ShouldNotBeNull().ShouldBeGreaterThan(0);
        monitoring.NotMeasured.ShouldNotBeEmpty();
        monitoring.Requests.Total.ShouldBeGreaterThan(0);

        var shopFashion = monitoring.Shops.Items.Single(s => s.StoreId == fashion.StoreId);
        shopFashion.ShouldSatisfyAllConditions(
            s => s.Products.ShouldBe(1),
            s => s.Orders.ShouldBe(1),
            s => s.Customers.ShouldBe(1),
            s => s.Members.ShouldBe(1),
            s => s.Requests.ShouldBeGreaterThan(0),
            s => s.StorageBytes.ShouldBe(0)); // local storage, no image uploaded

        var shopShoes = monitoring.Shops.Items.Single(s => s.StoreId == shoes.StoreId);
        shopShoes.ShouldSatisfyAllConditions(
            s => s.Products.ShouldBe(2),
            s => s.Orders.ShouldBe(0),
            s => s.Customers.ShouldBe(0));

        var search = await MonitoringAsync("?search=shoes");
        search.Shops.Items.ShouldHaveSingleItem().StoreId.ShouldBe(shoes.StoreId);
    }

    [Test]
    public async Task Logs_are_filtered_by_level_shop_dates_and_text()
    {
        var shop = await MerchantAsync("fashion");
        var now = Factory.Clock.GetUtcNow();
        await AddLogAsync(now.AddDays(-3), LogLevel.Warning, "Livraison lente");
        await AddLogAsync(now.AddDays(-2), LogLevel.Error, "Paiement en échec", shop.StoreId);
        await AddLogAsync(now.AddDays(-1), LogLevel.Critical, "Base de données injoignable");

        var all = await LogsAsync();
        all.Total.ShouldBe(3);
        all.Items[0].Message.ShouldBe("Base de données injoignable"); // newest first

        (await LogsAsync("?level=Error")).Items.Select(l => l.Level).ShouldBe(["Critical", "Error"]);
        (await LogsAsync($"?storeId={shop.StoreId}")).Items.ShouldHaveSingleItem().StoreName.ShouldBe("Ma Boutique");

        var from = Uri.EscapeDataString(now.AddDays(-2.5).ToString("O"));
        var to = Uri.EscapeDataString(now.AddDays(-1.5).ToString("O"));
        (await LogsAsync($"?from={from}&to={to}")).Items.ShouldHaveSingleItem().Message.ShouldBe("Paiement en échec");

        (await LogsAsync("?search=paiement")).Items.ShouldHaveSingleItem().Level.ShouldBe("Error");
        (await LogsAsync("?pageSize=2&page=2")).ShouldSatisfyAllConditions(
            p => p.Total.ShouldBe(3),
            p => p.Items.ShouldHaveSingleItem().Message.ShouldBe("Livraison lente"));

        // A wrong period is refused clearly.
        var wrong = await SendAsync(HttpMethod.Get, $"/api/v1/admin/logs?from={to}&to={from}", await AdminTokenAsync());
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Warnings_reach_the_log_table_cleaned_of_secrets_and_information_does_not()
    {
        DrainQueue();
        var logger = Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TuniShop.Tests.Logging");

        logger.LogInformation("Information ordinaire {Marker}", "INFO-1");
        logger.LogWarning(
            "Envoi refusé pour amina@mail.tn tel +216 98 123 456 password=Secret123 token: abc.def code 482913 {Marker}", "WARN-1");
        logger.LogError(
            new InvalidOperationException("Jeton Bearer eyJhbGciOi.eyJzdWIi.c2lnbmF0dXJl refusé"), "Échec du paiement {Marker}", "ERR-1");

        await Factory.Services.GetRequiredService<SystemLogWriter>().FlushAsync(CancellationToken.None);

        var lines = (await LogsAsync("?search=TuniShop.Tests.Logging")).Items;
        lines.Count.ShouldBe(2); // Information is not kept (D48)

        var warning = lines.Single(l => l.Level == "Warning");
        warning.Message.ShouldContain("WARN-1");
        warning.Message.ShouldContain("***@mail.tn");
        foreach (var secret in new[] { "amina@", "98 123 456", "Secret123", "abc.def", "482913" })
        {
            warning.Message.ShouldNotContain(secret);
        }

        var error = lines.Single(l => l.Level == "Error");
        error.Exception.ShouldNotBeNull().ShouldContain(nameof(InvalidOperationException));
        error.Exception.ShouldNotContain("eyJhbGciOi");
    }

    [Test]
    public async Task Old_log_lines_are_purged_after_the_retention()
    {
        var now = Factory.Clock.GetUtcNow();
        await AddLogAsync(now.AddDays(-31), LogLevel.Error, "Trop ancienne");
        await AddLogAsync(now.AddDays(-29), LogLevel.Error, "Encore gardée");

        (await Factory.Services.GetRequiredService<SystemLogWriter>().PurgeAsync(CancellationToken.None)).ShouldBe(1);

        (await LogsAsync()).Items.ShouldHaveSingleItem().Message.ShouldBe("Encore gardée");
    }

    [Test]
    public void The_scrubber_keeps_dates_amounts_and_order_numbers()
    {
        SecretScrubber.Clean("Commande 1001 du 2026-12-31 : 157,000 TND, coupon BIENVENUE")
            .ShouldBe("Commande 1001 du 2026-12-31 : 157,000 TND, coupon BIENVENUE");
    }
}
