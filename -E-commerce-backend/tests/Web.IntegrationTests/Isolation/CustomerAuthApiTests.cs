using System.Net;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Customer accounts of a storefront (Phase 4, US-074/075, D13, D26): sign-up with a code, login, refresh, logout,
/// on the shop's own address, and strict separation from other shops and from the merchant dashboard.
/// </summary>
public class CustomerAuthApiTests : StorefrontApiTestBase
{
    [Test]
    public async Task A_visitor_signs_up_with_a_code_sent_in_the_shops_name_and_is_signed_in()
    {
        var fashion = await MerchantAsync("fashion");

        var start = await StartSignUpAsync("fashion", email: " Client@Mail.TN ");
        start.StatusCode.ShouldBe(HttpStatusCode.OK, await start.Content.ReadAsStringAsync());
        var started = await ReadAsync<CustomerSignUpStartedDto>(start);
        started.MaskedDestination.ShouldBe("c***@mail.tn");

        var message = Factory.Messages.Messages.Last();
        message.To.ShouldBe("client@mail.tn");
        message.Text.ShouldContain("Ma Boutique"); // the shop's name, not the platform's
        message.Text.ShouldNotContain("TUNIshop", Case.Insensitive);

        var verify = await ShopAsync(HttpMethod.Post, "fashion", "/auth/verify",
            new { registrationId = started.RegistrationId, code = Factory.Messages.LastCodeFor("client@mail.tn") });

        verify.StatusCode.ShouldBe(HttpStatusCode.OK, await verify.Content.ReadAsStringAsync());
        var session = await ReadAsync<CustomerSessionDto>(verify);
        session.Customer.ShouldBe(new CustomerProfileDto("Sami Trabelsi", "client@mail.tn", null));

        var cookie = CustomerSetCookie(verify)!.ToLowerInvariant();
        cookie.ShouldContain("path=/api/v1/storefront/auth");
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("secure");
        cookie.ShouldContain("samesite=strict");

        var me = await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: session.AccessToken);
        me.StatusCode.ShouldBe(HttpStatusCode.OK, await me.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerProfileDto>(me)).Email.ShouldBe("client@mail.tn");

        await using var shop = CreateContext(fashion.StoreId);
        var customer = await shop.Customers.SingleAsync();
        var account = await shop.Users.SingleAsync(u => u.Id == customer.UserId);
        account.Kind.ShouldBe(UserKind.Customer);
        account.UserName.ShouldBe($"{fashion.StoreId}:client@mail.tn");
        account.EmailConfirmed.ShouldBeTrue();
        (await shop.CustomerRegistrations.SingleAsync()).CompletedAt.ShouldNotBeNull();
    }

    [Test]
    public async Task A_customer_can_sign_up_with_a_phone_number()
    {
        await MerchantAsync("fashion");

        var (session, _) = await SignUpAsync("fashion", phone: "98 123 456");

        Factory.Messages.Messages.Last().Channel.ShouldBe("sms");
        session.Customer.Phone.ShouldBe("+21698123456");
        (await CustomerLoginAsync("fashion", "+216 98 123 456")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_same_email_can_be_a_customer_of_two_shops_but_only_once_per_shop()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");

        await SignUpAsync("fashion", email: "client@mail.tn");
        await SignUpAsync("deco", email: "client@mail.tn"); // D13: another shop, another customer account

        var again = await StartSignUpAsync("fashion", email: "client@mail.tn");
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(again, "email")).ShouldContain(m => m.Contains("existe déjà"));
    }

    [Test]
    public async Task Sign_up_fields_are_checked_and_a_wrong_code_is_counted()
    {
        await MerchantAsync("fashion");

        var invalid = await ShopAsync(HttpMethod.Post, "fashion", "/auth/register",
            new { fullName = "", email = "pas-un-email", password = "court", confirmPassword = "autre" });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // A response body can be read only once: read the errors once, then check each field.
        var errors = (await ReadAsync<HttpValidationProblemDetails>(invalid)).Errors;
        errors.Keys.ShouldBe(new[] { "fullName", "email", "confirmPassword" }, ignoreOrder: true);

        var start = await StartSignUpAsync("fashion", email: "client@mail.tn");
        var registrationId = (await ReadAsync<CustomerSignUpStartedDto>(start)).RegistrationId;
        var rightCode = Factory.Messages.LastCodeFor("client@mail.tn");
        var wrongCode = rightCode == "000000" ? "111111" : "000000";

        var wrong = await ShopAsync(HttpMethod.Post, "fashion", "/auth/verify", new { registrationId, code = wrongCode });

        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(wrong, "code")).Single().ShouldContain("4 essai(s)");
        CustomerSetCookie(wrong).ShouldBeNull();
    }

    [Test]
    public async Task A_sign_up_started_on_one_shop_cannot_be_finished_on_another()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");

        var start = await StartSignUpAsync("fashion", email: "client@mail.tn");
        var registrationId = (await ReadAsync<CustomerSignUpStartedDto>(start)).RegistrationId;

        var elsewhere = await ShopAsync(HttpMethod.Post, "deco", "/auth/verify",
            new { registrationId, code = Factory.Messages.LastCodeFor("client@mail.tn") });

        elsewhere.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(elsewhere, "registrationId")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_customer_logs_in_only_on_their_own_shop_and_never_on_the_dashboard()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");
        await SignUpAsync("fashion", email: "client@mail.tn");

        var login = await CustomerLoginAsync("fashion", "client@mail.tn");
        login.StatusCode.ShouldBe(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        CustomerSetCookie(login).ShouldNotBeNull();

        (await CustomerLoginAsync("fashion", "client@mail.tn", "Mauvais1")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // Same credentials on another shop: this person is not its customer.
        (await CustomerLoginAsync("deco", "client@mail.tn")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // A customer account cannot open the merchant dashboard.
        (await LoginAsync("client@mail.tn")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // A merchant's staff account is not a customer of the storefront.
        (await CustomerLoginAsync("fashion", "owner@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_customer_token_works_only_in_the_customer_area_of_its_own_shop()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        (await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ShopAsync(HttpMethod.Get, "deco", "/account/me", token: customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Merchant endpoints refuse a customer, on any address.
        (await GetWithTokenAsync("/api/v1/products", customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetWithTokenAsync("/api/v1/store/members", customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, "/api/v1/categories", customer.AccessToken, new { name = "Piratée" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_customer_area_needs_a_customer_of_the_shop()
    {
        var fashion = await MerchantAsync("fashion");

        (await ShopAsync(HttpMethod.Get, "fashion", "/account/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // The shop's own Owner is staff, not a customer.
        var staff = await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: fashion.Token);
        staff.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemDetailAsync(staff)).ShouldBe(CurrentCustomer.CustomersOnlyMessage);
    }

    [Test]
    public async Task Each_customer_sees_only_their_own_profile()
    {
        await MerchantAsync("fashion");
        var (amina, _) = await SignUpAsync("fashion", email: "amina@mail.tn");
        var (sami, _) = await SignUpAsync("fashion", email: "sami@mail.tn");

        var aminaMe = await ReadAsync<CustomerProfileDto>(await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: amina.AccessToken));
        var samiMe = await ReadAsync<CustomerProfileDto>(await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: sami.AccessToken));

        aminaMe.Email.ShouldBe("amina@mail.tn");
        samiMe.Email.ShouldBe("sami@mail.tn");
    }

    [Test]
    public async Task The_session_is_refreshed_with_rotation_and_closed_by_logout()
    {
        await MerchantAsync("fashion");
        var (_, first) = await SignUpAsync("fashion", email: "client@mail.tn");

        var refreshed = await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh", cookie: first);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK, await refreshed.Content.ReadAsStringAsync());
        var second = CustomerTokenFrom(refreshed);
        second.ShouldNotBe(first);
        (await ReadAsync<CustomerSessionDto>(refreshed)).Customer.Email.ShouldBe("client@mail.tn");

        var logout = await ShopAsync(HttpMethod.Post, "fashion", "/auth/logout", cookie: second);
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh", cookie: second)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_session_of_another_shop_or_of_the_dashboard_cannot_be_refreshed_here()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");
        var (_, merchantRefresh) = await RegisterMerchantAsync("bijoux", email: "owner@bijoux.tn");
        var (_, fashionRefresh) = await SignUpAsync("fashion", email: "client@mail.tn");

        (await ShopAsync(HttpMethod.Post, "deco", "/auth/refresh", cookie: fashionRefresh)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh", cookie: merchantRefresh)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_blocked_customer_cannot_log_in_and_loses_the_open_session()
    {
        var fashion = await MerchantAsync("fashion");
        var (customer, refresh) = await SignUpAsync("fashion", email: "client@mail.tn");

        await using (var shop = CreateContext(fashion.StoreId))
        {
            (await shop.Customers.SingleAsync()).Block("Commandes jamais récupérées");
            await shop.SaveChangesAsync();
        }

        var login = await CustomerLoginAsync("fashion", "client@mail.tn");
        login.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemDetailAsync(login)).ShouldBe(CustomerSessionIssuer.BlockedMessage);

        (await ShopAsync(HttpMethod.Get, "fashion", "/account/me", token: customer.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh", cookie: refresh)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Customer_accounts_exist_only_on_a_shop_address()
    {
        await MerchantAsync("fashion");

        (await PostAsync("/api/v1/storefront/auth/login", new { identifier = "client@mail.tn", password = DefaultPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await PostAsync("/api/v1/storefront/auth/register", new
        {
            fullName = "Sami", email = "client@mail.tn", password = DefaultPassword, confirmPassword = DefaultPassword,
        })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
