using System.Globalization;
using System.Net;
using CleanArchitecture.Application.Features.Dashboard;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Merchant dashboard (US-052…054, D36): KPIs, daily and monthly sales, popular products — from the stored orders,
/// in the shop's days, never mixing shops. Deliveries are dated with the test clock (tokens are issued before it moves).
/// </summary>
public class DashboardApiTests : SaasApiTestBase
{
    private static readonly TimeZoneInfo Tunis = TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone)
        ? zone
        : TimeZoneInfo.CreateCustomTimeZone("Tunisia", TimeSpan.FromHours(1), "Tunisie", "Tunisie");

    private static DateOnly ShopDay(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Tunis).DateTime);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task DeliverAsync(string token, int number)
    {
        await MoveAsync(token, number, "Pending", "Confirmed");
        await MoveAsync(token, number, "Confirmed", "Preparing");
        await MoveAsync(token, number, "Preparing", "Shipped");
        await MoveAsync(token, number, "Shipped", "Delivered");
    }

    private async Task<int> OrderAsync(ShopCustomer customer, int deliveryId, int productId, int quantity, string subdomain = "fashion")
    {
        await AddToCartAsync(customer, productId, quantity, subdomain: subdomain);
        return (await PlaceAsync(customer, deliveryId, subdomain)).Number;
    }

    private async Task<T> GetAsync<T>(string token, string path)
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/dashboard/{path}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    [Test]
    public async Task An_empty_shop_has_zero_everywhere()
    {
        var shop = await MerchantAsync("fashion");

        var kpis = await GetAsync<DashboardKpisDto>(shop.Token, "kpis");
        kpis.ShouldSatisfyAllConditions(
            k => k.Revenue.ShouldBe(0m),
            k => k.Orders.ShouldBe(0),
            k => k.ProductsSold.ShouldBe(0),
            k => k.Customers.ShouldBe(0),
            k => (k.To.DayNumber - k.From.DayNumber).ShouldBe(29)); // the last 30 days by default

        var sales = await GetAsync<SalesChartDto>(shop.Token, "sales");
        sales.Points.Count.ShouldBe(30);
        sales.Points.ShouldAllBe(p => p.Revenue == 0m && p.Orders == 0);

        (await GetAsync<List<TopProductDto>>(shop.Token, "top-products")).ShouldBeEmpty();
    }

    [Test]
    public async Task Revenue_counts_delivered_orders_only_and_orders_exclude_cancelled_ones()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 7m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 50);
        var customer = await CustomerAsync("client@fashion.tn");

        var delivered = await OrderAsync(customer, delivery.Id, shirt.Id, 2); // 2 × 50 + 7 = 107
        var cancelled = await OrderAsync(customer, delivery.Id, shirt.Id, 3);
        await OrderAsync(customer, delivery.Id, shirt.Id, 1);                  // stays Pending
        var returned = await OrderAsync(customer, delivery.Id, shirt.Id, 4);
        await DeliverAsync(shop.Token, delivered);
        await MoveAsync(shop.Token, cancelled, "Pending", "Cancelled");
        await DeliverAsync(shop.Token, returned);
        await MoveAsync(shop.Token, returned, "Delivered", "Returned", restock: true);

        var kpis = await GetAsync<DashboardKpisDto>(shop.Token, "kpis");

        kpis.ShouldSatisfyAllConditions(
            k => k.Revenue.ShouldBe(107m),       // the returned order is not revenue
            k => k.ProductsSold.ShouldBe(2),
            k => k.Orders.ShouldBe(3),           // delivered + pending + returned; the cancelled one is not counted
            k => k.Customers.ShouldBe(1),
            k => k.NewCustomers.ShouldBe(1));
    }

    [Test]
    public async Task Daily_sales_put_each_delivery_on_its_shop_day()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 0m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 40m, initialStock: 50);
        var customer = await CustomerAsync("client@fashion.tn");
        var first = await OrderAsync(customer, delivery.Id, shirt.Id, 1);
        var second = await OrderAsync(customer, delivery.Id, shirt.Id, 2);
        var third = await OrderAsync(customer, delivery.Id, shirt.Id, 3);
        var start = Factory.Clock.Now;

        await DeliverAsync(shop.Token, first);
        Factory.Clock.Now = start.AddDays(2);
        await DeliverAsync(shop.Token, second);
        await DeliverAsync(shop.Token, third);

        var from = ShopDay(start);
        var to = ShopDay(start.AddDays(2));
        var sales = await GetAsync<SalesChartDto>(shop.Token, $"sales?from={Day(from)}&to={Day(to)}&granularity=Day");

        sales.Points.Select(p => p.Period).ShouldBe(new[] { from, from.AddDays(1), to });
        sales.Points.Select(p => p.Revenue).ShouldBe(new[] { 40m, 0m, 200m });
        sales.Points.Select(p => p.DeliveredOrders).ShouldBe(new[] { 1, 0, 2 });
        sales.Points.Select(p => p.ProductsSold).ShouldBe(new[] { 1, 0, 5 });
        sales.Points[0].Orders.ShouldBe(3); // all three were placed on the first day

        // A period that ends before the last deliveries leaves them out.
        var firstDayOnly = await GetAsync<DashboardKpisDto>(shop.Token, $"kpis?from={Day(from)}&to={Day(from)}");
        firstDayOnly.Revenue.ShouldBe(40m);
    }

    [Test]
    public async Task Weekly_sales_group_the_deliveries_by_week_from_monday()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 0m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 40m, initialStock: 50);
        var customer = await CustomerAsync("client@fashion.tn");
        var first = await OrderAsync(customer, delivery.Id, shirt.Id, 1);
        var second = await OrderAsync(customer, delivery.Id, shirt.Id, 2);
        var start = Factory.Clock.Now;

        await DeliverAsync(shop.Token, first);
        Factory.Clock.Now = start.AddDays(8); // always another week
        await DeliverAsync(shop.Token, second);

        var from = ShopDay(start);
        var to = ShopDay(start.AddDays(8));
        var sales = await GetAsync<SalesChartDto>(shop.Token, $"sales?from={Day(from)}&to={Day(to)}&granularity=Week");

        static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        sales.Granularity.ShouldBe(SalesGranularity.Week);
        sales.Points.ShouldAllBe(p => p.Period.DayOfWeek == DayOfWeek.Monday);
        sales.Points.First().Period.ShouldBe(Monday(from));
        sales.Points.Last().Period.ShouldBe(Monday(to));
        sales.Points.First().Revenue.ShouldBe(40m);
        sales.Points.Last().Revenue.ShouldBe(80m);
        sales.Points.Sum(p => p.DeliveredOrders).ShouldBe(2);
        sales.Points.First().Orders.ShouldBe(2); // both were placed in the first week
    }

    [Test]
    public async Task Monthly_sales_group_the_deliveries_by_month()
    {
        var shop = await MerchantAsync("fashion");
        await PayAsync(shop, await BusinessAsync(), "Yearly"); // the shop must stay open for 40 days
        var delivery = await DeliveryAsync(shop.Token, fee: 0m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 100m, initialStock: 50);
        var customer = await CustomerAsync("client@fashion.tn");
        var first = await OrderAsync(customer, delivery.Id, shirt.Id, 1);
        var second = await OrderAsync(customer, delivery.Id, shirt.Id, 1);
        var start = Factory.Clock.Now;

        await DeliverAsync(shop.Token, first);
        Factory.Clock.Now = start.AddDays(40);
        await DeliverAsync(shop.Token, second);

        var firstMonth = new DateOnly(ShopDay(start).Year, ShopDay(start).Month, 1);
        var lastDay = ShopDay(start.AddDays(40));
        var sales = await GetAsync<SalesChartDto>(
            shop.Token, $"sales?from={Day(firstMonth)}&to={Day(lastDay)}&granularity=Month");

        sales.Points.First().Period.ShouldBe(firstMonth);
        sales.Points.Last().Period.ShouldBe(new DateOnly(lastDay.Year, lastDay.Month, 1));
        sales.Points.Sum(p => p.Revenue).ShouldBe(200m);
        sales.Points.First().Revenue.ShouldBe(100m);
        sales.Points.Last().Revenue.ShouldBe(100m);
    }

    [Test]
    public async Task Popular_products_are_ranked_by_units_delivered_and_keep_deleted_products()
    {
        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token, fee: 0m);
        var shirt = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 50);
        var dress = await CreateProductAsync(shop.Token, "RO-01", "Robe", price: 80m, initialStock: 50);
        var hat = await CreateProductAsync(shop.Token, "CA-01", "Casquette", price: 20m, initialStock: 50);
        var customer = await CustomerAsync("client@fashion.tn");

        await DeliverAsync(shop.Token, await OrderAsync(customer, delivery.Id, shirt.Id, 3));
        await DeliverAsync(shop.Token, await OrderAsync(customer, delivery.Id, dress.Id, 5));
        await OrderAsync(customer, delivery.Id, shirt.Id, 7);                                   // Pending: not sold yet
        var cancelled = await OrderAsync(customer, delivery.Id, hat.Id, 10);
        await MoveAsync(shop.Token, cancelled, "Pending", "Cancelled");                         // never sold
        (await SendAsync(HttpMethod.Delete, $"/api/v1/products/{dress.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var top = await GetAsync<List<TopProductDto>>(shop.Token, "top-products");

        top.Count.ShouldBe(2);
        top[0].ShouldSatisfyAllConditions(
            p => p.Name.ShouldBe("Robe"),
            p => p.QuantitySold.ShouldBe(5),
            p => p.Revenue.ShouldBe(400m),
            p => p.ProductId.ShouldBeNull(),       // deleted since: its sales are kept
            p => p.StillInCatalogue.ShouldBeFalse());
        top[1].ShouldSatisfyAllConditions(
            p => p.ProductId.ShouldBe(shirt.Id),
            p => p.QuantitySold.ShouldBe(3),
            p => p.StillInCatalogue.ShouldBeTrue());
        (await GetAsync<List<TopProductDto>>(shop.Token, "top-products?limit=1")).Single().Name.ShouldBe("Robe");
    }

    [Test]
    public async Task Each_shop_sees_only_its_own_figures_and_only_owner_and_administrator_see_them()
    {
        var (fashion, _, _, order) = await OrderedAsync(price: 60m, quantity: 1);
        await DeliverAsync(fashion.Token, order.Number);
        var deco = await MerchantAsync("deco");

        (await GetAsync<DashboardKpisDto>(fashion.Token, "kpis")).Revenue.ShouldBeGreaterThan(0m);
        (await GetAsync<DashboardKpisDto>(deco.Token, "kpis")).ShouldSatisfyAllConditions(
            k => k.Revenue.ShouldBe(0m),
            k => k.Orders.ShouldBe(0),
            k => k.Customers.ShouldBe(0));
        (await GetAsync<List<TopProductDto>>(deco.Token, "top-products")).ShouldBeEmpty();

        var administrator = await StaffTokenAsync(fashion.StoreId, StoreRole.Administrator);
        var orders = await StaffTokenAsync(fashion.StoreId, StoreRole.OrderManager);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/kpis", administrator)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/kpis", orders)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/sales", token: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Invalid_periods_are_refused()
    {
        var shop = await MerchantAsync("fashion");

        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/kpis?from=2026-12-10&to=2026-12-01", shop.Token))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/sales?from=2025-01-01&to=2026-12-01&granularity=Day", shop.Token))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/sales?from=2025-01-01&to=2026-12-01&granularity=Month", shop.Token))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Get, "/api/v1/dashboard/top-products?limit=500", shop.Token))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
