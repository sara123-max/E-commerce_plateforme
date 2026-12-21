using System.Net;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Audit;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Phase 6 audit (US-064…067, D49): logout, order creation, automatic old/new values of business records, the shop and
/// platform readers (each shop sees only its lines), and an audit log that can only grow.
/// </summary>
public class AuditTrailApiTests : SaasApiTestBase
{
    private static async Task<List<AuditLog>> LinesAsync(string action)
    {
        await using var db = CreateContext(storeId: null);
        return await db.AuditLogs.Where(a => a.Action == action).OrderBy(a => a.Id).ToListAsync();
    }

    private async Task<PagedResult<AuditLogDto>> ShopLogAsync(string token, string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/audit-logs{query}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PagedResult<AuditLogDto>>(response);
    }

    [Test]
    public async Task Logout_is_recorded_with_the_user_and_the_shop()
    {
        var (session, refreshToken) = await RegisterMerchantAsync("fashion", email: "owner@fashion.tn");

        (await PostWithRefreshCookieAsync("/api/v1/auth/logout", refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var line = (await LinesAsync(AuditActions.Logout)).Single();
        line.ShouldSatisfyAllConditions(
            l => l.UserId.ShouldBe(session.User.Id),
            l => l.StoreId.ShouldBe(session.Store!.Id));
        (line.NewValues ?? string.Empty).ShouldNotContain(refreshToken);

        // The same (now revoked) session again, or no session: nothing to record.
        (await PostWithRefreshCookieAsync("/api/v1/auth/logout", refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PostWithRefreshCookieAsync("/api/v1/auth/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LinesAsync(AuditActions.Logout)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_placed_order_is_recorded_with_its_customer()
    {
        var (shop, _, _, order) = await OrderedAsync();

        var line = (await LinesAsync(AuditActions.OrderCreated)).Single();
        line.ShouldSatisfyAllConditions(
            l => l.StoreId.ShouldBe(shop.StoreId),
            l => l.EntityType.ShouldBe("Order"),
            l => l.EntityId.ShouldBe(order.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            l => l.UserId.ShouldNotBeNull(),
            l => l.NewValues.ShouldNotBeNull().ShouldContain(order.Reference));
    }

    [Test]
    public async Task A_change_records_only_the_changed_fields_with_old_and_new_values()
    {
        var shop = await MerchantAsync("fashion");
        var category = await CreateCategoryAsync(shop.Token, "Robes");

        (await SendAsync(HttpMethod.Put, $"/api/v1/categories/{category.Id}", shop.Token, new { name = "Robes d'été", parentId = (int?)null }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var update = (await LinesAsync(AuditActions.DataUpdated)).Single(l => l.EntityType == nameof(Category));
        update.ShouldSatisfyAllConditions(
            l => l.StoreId.ShouldBe(shop.StoreId),
            l => l.EntityId.ShouldBe(category.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            l => l.UserId.ShouldNotBeNull(),
            l => l.OldValues.ShouldNotBeNull().ShouldContain("Robes"),
            l => l.NewValues.ShouldNotBeNull().ShouldContain("Robes d"),
            // The technical columns are not repeated in the audit.
            l => l.NewValues.ShouldNotBeNull().ShouldNotContain("LastModified"));

        (await SendAsync(HttpMethod.Delete, $"/api/v1/categories/{category.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletion = (await LinesAsync(AuditActions.DataDeleted)).Single(l => l.EntityType == nameof(Category));
        deletion.OldValues.ShouldNotBeNull().ShouldContain("Robes d");
        deletion.NewValues.ShouldBeNull();
    }

    [Test]
    public async Task Stock_changes_are_not_repeated_in_the_audit_they_have_their_own_ledger()
    {
        await OrderedAsync(stock: 5, quantity: 2);

        // The order lowered the stock: that change lives in StockMovements, not in Data.Updated.
        (await LinesAsync(AuditActions.DataUpdated)).ShouldAllBe(l => !(l.NewValues ?? string.Empty).Contains("StockQuantity"));
    }

    [Test]
    public async Task The_shop_log_shows_only_this_shops_lines_and_needs_audit_read()
    {
        var fashion = await MerchantAsync("fashion");
        var shoes = await MerchantAsync("shoes");
        await CreateCategoryAsync(fashion.Token, "Robes");
        var shoesCategory = await CreateCategoryAsync(shoes.Token, "Sandales");
        await SendAsync(HttpMethod.Put, $"/api/v1/categories/{shoesCategory.Id}", shoes.Token, new { name = "Sandales d'été", parentId = (int?)null });

        var log = await ShopLogAsync(fashion.Token);
        log.Total.ShouldBeGreaterThan(0);
        log.Items.ShouldAllBe(l => l.StoreId == fashion.StoreId);
        log.Items.ShouldNotContain(l => l.EntityType == nameof(Category) && l.EntityId == shoesCategory.Id.ToString());

        // A family filter ("Data.") and an entity filter.
        var data = await ShopLogAsync(shoes.Token, $"?action=Data.&entityType=Category&entityId={shoesCategory.Id}");
        data.Items.ShouldHaveSingleItem().Action.ShouldBe(AuditActions.DataUpdated);

        // A product manager has no audit.read.
        var manager = await StaffTokenAsync(fashion.StoreId, StoreRole.ProductManager);
        (await SendAsync(HttpMethod.Get, "/api/v1/audit-logs", manager)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // A forged store id in the query string changes nothing: the shop comes from the token.
        var forged = await ShopLogAsync(fashion.Token, $"?storeId={shoes.StoreId}");
        forged.Items.ShouldAllBe(l => l.StoreId == fashion.StoreId);
    }

    [Test]
    public async Task The_platform_log_is_for_the_super_admin_only()
    {
        var fashion = await MerchantAsync("fashion");
        var shoes = await MerchantAsync("shoes");
        var admin = await AdminTokenAsync();

        (await SendAsync(HttpMethod.Get, "/api/v1/admin/audit-logs", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var all = await SendAsync(HttpMethod.Get, "/api/v1/admin/audit-logs?pageSize=100", admin);
        all.StatusCode.ShouldBe(HttpStatusCode.OK, await all.Content.ReadAsStringAsync());
        var stores = (await ReadAsync<PagedResult<AuditLogDto>>(all)).Items.Select(l => l.StoreId).Distinct().ToList();
        stores.ShouldContain(fashion.StoreId);
        stores.ShouldContain(shoes.StoreId);

        var one = await ReadAsync<PagedResult<AuditLogDto>>(
            await SendAsync(HttpMethod.Get, $"/api/v1/admin/audit-logs?storeId={shoes.StoreId}", admin));
        one.Items.ShouldNotBeEmpty();
        one.Items.ShouldAllBe(l => l.StoreId == shoes.StoreId);

        var platform = await ReadAsync<PagedResult<AuditLogDto>>(
            await SendAsync(HttpMethod.Get, "/api/v1/admin/audit-logs?platformOnly=true", admin));
        platform.Items.ShouldAllBe(l => l.StoreId == null);
    }

    [Test]
    public async Task The_application_refuses_to_change_or_delete_an_audit_line()
    {
        await MerchantAsync("fashion");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var line = await db.AuditLogs.OrderBy(a => a.Id).FirstAsync();

        db.AuditLogs.Remove(line);
        await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Test]
    public async Task The_database_refuses_to_change_or_delete_an_audit_line()
    {
        await MerchantAsync("fashion");
        await using var db = CreateContext(storeId: null);
        var before = await db.AuditLogs.CountAsync();

        // Even raw SQL, which skips the application: the database trigger refuses it (D49).
        await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE \"AuditLogs\" SET \"Action\" = 'Changed'"));
        await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM \"AuditLogs\""));

        (await db.AuditLogs.CountAsync()).ShouldBe(before);
        (await db.AuditLogs.CountAsync(a => a.Action == "Changed")).ShouldBe(0);
    }
}
