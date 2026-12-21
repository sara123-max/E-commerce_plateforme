using System.Globalization;
using System.Net;
using CleanArchitecture.Application.Features.Dashboard;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Storefront audience and loyalty (D51): visits (one per visitor and day), visitors right now, unique product views,
/// today against yesterday (visits at the same time, orders over the whole day), the previous period of the KPIs and the most loyal customers. Each shop
/// sees only its own figures; the shop always comes from the request host.
/// </summary>
public class StoreAnalyticsApiTests : SaasApiTestBase
{
    private static readonly TimeZoneInfo Tunis = TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone)
        ? zone
        : TimeZoneInfo.CreateCustomTimeZone("Tunisia", TimeSpan.FromHours(1), "Tunisie", "Tunisie");

    private static DateOnly ShopDay(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Tunis).DateTime);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> VisitAsync(Guid visitor, int? productId = null, string subdomain = "fashion") =>
        ShopAsync(HttpMethod.Post, subdomain, "/visits", new { visitorId = visitor, productId });

    private async Task VisitOkAsync(Guid visitor, int? productId = null, string subdomain = "fashion")
    {
        var response = await VisitAsync(visitor, productId, subdomain);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<T> DashboardAsync<T>(string token, string path)
    {
        var response = await SendAsync(HttpMethod.Get, $"/api/v1/dashboard/{path}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<T>(response);
    }

    private async Task DeliverAsync(string token, int number)
    {
        await MoveAsync(token, number, "Pending", "Confirmed");
        await MoveAsync(token, number, "Confirmed", "Preparing");
        await MoveAsync(token, number, "Preparing", "Shipped");
        await MoveAsync(token, number, "Shipped", "Delivered");
    }

    [Test]
    public async Task A_visitor_counts_once_per_day_and_every_page_view_is_kept()
    {
        var shop = await MerchantAsync("fashion");
        var amina = Guid.NewGuid();
        var sami = Guid.NewGuid();

        await VisitOkAsync(amina);
        await VisitOkAsync(amina);
        await VisitOkAsync(amina);
        await VisitOkAsync(sami);

        var today = await DashboardAsync<DashboardTodayDto>(shop.Token, "today");
        today.Visits.ShouldBe(2);
        today.VisitorsNow.ShouldBe(2);

        await using var db = CreateContext(shop.StoreId);
        (await db.StoreVisits.SingleAsync(v => v.VisitorId == amina)).PageViews.ShouldBe(3);

        // Ten minutes later nobody is "right now" any more, but the day's visits stay.
        Factory.Clock.Now = Factory.Clock.Now.AddMinutes(10);
        var later = await DashboardAsync<DashboardTodayDto>(shop.Token, "today");
        later.VisitorsNow.ShouldBe(0);
        later.Visits.ShouldBe(2);
    }

    [Test]
    public async Task Product_views_are_unique_per_visitor_and_only_for_this_shops_products_on_sale()
    {
        var fashion = await MerchantAsync("fashion");
        var shoes = await MerchantAsync("shoes");
        var shirt = await CreateProductAsync(fashion.Token, "CH-01", "Chemise en lin");
        var dress = await CreateProductAsync(fashion.Token, "RB-01", "Robe d'été");
        var hidden = await CreateProductAsync(fashion.Token, "BR-01", "Masqué", status: "Inactive");
        var sandal = await CreateProductAsync(shoes.Token, "SA-01", "Sandale");
        var (one, two, three) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        await VisitOkAsync(one, shirt.Id);
        await VisitOkAsync(one, shirt.Id); // a reload: still one view
        await VisitOkAsync(two, shirt.Id);
        await VisitOkAsync(three, shirt.Id);
        await VisitOkAsync(one, dress.Id);
        await VisitOkAsync(two, hidden.Id);  // not on sale: a plain page view
        await VisitOkAsync(two, sandal.Id);  // another shop's product: a plain page view
        await VisitOkAsync(two, 999_999);    // unknown: a plain page view

        var viewed = await DashboardAsync<MostViewedProductsDto>(fashion.Token, "most-viewed-products");
        viewed.TotalViews.ShouldBe(4);
        viewed.Products.Select(p => (p.Name, p.Views)).ShouldBe(new[] { ("Chemise en lin", 3), ("Robe d'été", 1) });

        // The other shop saw nothing: its product was viewed on the wrong address.
        (await DashboardAsync<MostViewedProductsDto>(shoes.Token, "most-viewed-products")).TotalViews.ShouldBe(0);
        (await DashboardAsync<DashboardTodayDto>(shoes.Token, "today")).Visits.ShouldBe(0);

        var top1 = await DashboardAsync<MostViewedProductsDto>(fashion.Token, "most-viewed-products?limit=1");
        top1.Products.ShouldHaveSingleItem().Name.ShouldBe("Chemise en lin");
    }

    [Test]
    public async Task A_visit_needs_a_visitor_id_and_a_shop_address()
    {
        await MerchantAsync("fashion");

        (await VisitAsync(Guid.Empty)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // On the platform address there is no shop: 404, nothing recorded.
        (await SendAsync(HttpMethod.Post, "/api/v1/storefront/visits", null, new { visitorId = Guid.NewGuid() }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var db = CreateContext(storeId: null);
        (await db.StoreVisits.IgnoreQueryFilters().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Today_compares_visits_at_the_same_time_and_orders_with_the_whole_of_yesterday()
    {
        // The clock only moves forward: the shop's trial starts now (D46), its storefront is closed before.
        var yesterday = Factory.Clock.Now;
        if (TimeZoneInfo.ConvertTime(yesterday, Tunis).TimeOfDay > new TimeSpan(22, 59, 0))
        {
            Assert.Ignore("Too close to midnight in the shop's time zone for a same-time comparison.");
        }

        var shop = await MerchantAsync("fashion");
        var delivery = await DeliveryAsync(shop.Token);
        var product = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 20);
        var customer = await CustomerAsync("client@fashion.tn");

        // "Yesterday": one visit and one order before the time of day of "now"; one visit and one order after it
        // (the visit is not compared, the order is: orders are compared with the whole day).
        await VisitOkAsync(Guid.NewGuid());
        await AddToCartAsync(customer, product.Id, 1);
        await PlaceAsync(customer, delivery.Id);
        Factory.Clock.Now = yesterday.AddMinutes(60);
        await VisitOkAsync(Guid.NewGuid());
        await AddToCartAsync(customer, product.Id, 3);
        await PlaceAsync(customer, delivery.Id);

        // "Today" (yesterday + 1 day + 30 minutes): two visits, two orders (one of them cancelled).
        Factory.Clock.Now = yesterday.AddDays(1).AddMinutes(30);
        await VisitOkAsync(Guid.NewGuid());
        await VisitOkAsync(Guid.NewGuid());
        await AddToCartAsync(customer, product.Id, 2);
        await PlaceAsync(customer, delivery.Id);
        await AddToCartAsync(customer, product.Id, 1);
        var cancelled = await PlaceAsync(customer, delivery.Id);
        await MoveAsync(shop.Token, cancelled.Number, "Pending", "Cancelled");

        var today = await DashboardAsync<DashboardTodayDto>(shop.Token, "today");

        today.ShouldSatisfyAllConditions(
            t => t.Day.ShouldBe(ShopDay(yesterday).AddDays(1)),
            t => t.Visits.ShouldBe(2),
            t => t.VisitsYesterday.ShouldBe(1),
            t => t.Orders.ShouldBe(1),
            t => t.OrdersYesterday.ShouldBe(2),
            t => t.OrderedAmount.ShouldBe(107m),          // 2 × 50 + 7 delivery
            t => t.OrderedAmountYesterday.ShouldBe(214m)); // (50 + 7) + (3 × 50 + 7)
    }

    [Test]
    public async Task The_kpis_include_visits_and_the_previous_period_of_the_same_length()
    {
        var shop = await MerchantAsync("fashion");
        var start = Factory.Clock.Now;

        // Period = days 4 and 5; previous period = days 2 and 3; day 0 is in neither.
        await VisitOkAsync(Guid.NewGuid());
        Factory.Clock.Now = start.AddDays(2);
        await VisitOkAsync(Guid.NewGuid());
        await VisitOkAsync(Guid.NewGuid());
        Factory.Clock.Now = start.AddDays(5);
        await VisitOkAsync(Guid.NewGuid());
        await VisitOkAsync(Guid.NewGuid());
        await VisitOkAsync(Guid.NewGuid());

        var to = ShopDay(start).AddDays(5);
        var week = await DashboardAsync<DashboardKpisDto>(
            shop.Token, $"kpis?from={Day(to.AddDays(-1))}&to={Day(to)}");

        week.ShouldSatisfyAllConditions(
            k => k.Visits.ShouldBe(3),
            k => k.Previous.From.ShouldBe(to.AddDays(-3)),
            k => k.Previous.To.ShouldBe(to.AddDays(-2)),
            k => k.Previous.Visits.ShouldBe(2),
            k => k.Changes.Visits.ShouldBe(50.0m),
            // Nothing sold in either period: no base for a percentage.
            k => k.Changes.Revenue.ShouldBeNull());
    }

    [Test]
    public async Task Loyal_customers_are_ranked_by_delivered_orders_then_spending()
    {
        var shop = await MerchantAsync("fashion");
        // Every token is issued before the clock moves (tokens are checked against the real clock).
        var other = await MerchantAsync("shoes");
        var delivery = await DeliveryAsync(shop.Token);
        var product = await CreateProductAsync(shop.Token, "CH-01", "Chemise", price: 50m, initialStock: 50);
        var amina = await CustomerAsync("amina@mail.tn");
        var youssef = await CustomerAsync("youssef@mail.tn");
        var sarra = await CustomerAsync("sarra@mail.tn");

        async Task<int> OrderAsync(ShopCustomer customer, int quantity)
        {
            await AddToCartAsync(customer, product.Id, quantity);
            return (await PlaceAsync(customer, delivery.Id)).Number;
        }

        // Amina: 2 delivered. Youssef: 2 delivered, more money. Sarra: 1 delivered + 1 cancelled (not counted).
        await DeliverAsync(shop.Token, await OrderAsync(amina, 1));
        await DeliverAsync(shop.Token, await OrderAsync(amina, 1));
        await DeliverAsync(shop.Token, await OrderAsync(youssef, 3));
        await DeliverAsync(shop.Token, await OrderAsync(youssef, 1));
        await DeliverAsync(shop.Token, await OrderAsync(sarra, 1));
        await MoveAsync(shop.Token, await OrderAsync(sarra, 5), "Pending", "Cancelled");
        Factory.Clock.Now = Factory.Clock.Now.AddMinutes(5);
        await OrderAsync(amina, 1); // pending: not counted, but it is her latest order

        var loyal = await DashboardAsync<List<LoyalCustomerDto>>(shop.Token, "loyal-customers");

        loyal.Select(c => c.Email).ShouldBe(new[] { "youssef@mail.tn", "amina@mail.tn", "sarra@mail.tn" });
        loyal.Select(c => (c.DeliveredOrders, c.TotalSpent)).ShouldBe(new[] { (2, 214m), (2, 114m), (1, 57m) });
        loyal[0].City.ShouldBe("Tunis");
        loyal[1].LastOrderAt.ShouldBeGreaterThan(loyal[2].LastOrderAt);

        (await DashboardAsync<List<LoyalCustomerDto>>(shop.Token, "loyal-customers?limit=1")).ShouldHaveSingleItem();

        // Another shop: none of these customers.
        (await DashboardAsync<List<LoyalCustomerDto>>(other.Token, "loyal-customers")).ShouldBeEmpty();
    }

    [Test]
    public async Task Only_staff_with_dashboard_view_read_the_audience()
    {
        var shop = await MerchantAsync("fashion");
        var products = await StaffTokenAsync(shop.StoreId, StoreRole.ProductManager);

        foreach (var path in new[] { "today", "most-viewed-products", "loyal-customers" })
        {
            (await SendAsync(HttpMethod.Get, $"/api/v1/dashboard/{path}", products)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await SendAsync(HttpMethod.Get, $"/api/v1/dashboard/{path}", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }
}
