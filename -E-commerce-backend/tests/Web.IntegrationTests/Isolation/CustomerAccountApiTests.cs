using System.Net;
using CleanArchitecture.Application.Features.CustomerAccount;
using Microsoft.AspNetCore.Http;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Espace Client (Phase 4): profile, delivery addresses and forgotten password of a storefront customer.
/// A customer only ever reaches their own data, in their own shop.
/// </summary>
public class CustomerAccountApiTests : StorefrontApiTestBase
{
    private static object Address(
        string street = "12 rue de Marseille", string governorate = "Tunis", bool isDefault = false, string phone = "98 123 456") => new
    {
        label = "Maison",
        fullName = "Sami Trabelsi",
        phone,
        street,
        city = "Tunis",
        governorate,
        postalCode = "1001",
        isDefault,
    };

    private async Task<CustomerAddressDto> AddAddressAsync(string token, object address, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Post, subdomain, "/account/addresses", address, token);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CustomerAddressDto>(response);
    }

    private async Task<List<CustomerAddressDto>> AddressesAsync(string token, string subdomain = "fashion")
    {
        var response = await ShopAsync(HttpMethod.Get, subdomain, "/account/addresses", token: token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<List<CustomerAddressDto>>(response);
    }

    [Test]
    public async Task The_customer_changes_their_name()
    {
        await MerchantAsync("fashion");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        var updated = await ShopAsync(HttpMethod.Put, "fashion", "/account/me", new { fullName = "  Sami Ben Salah " }, customer.AccessToken);

        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerProfileDto>(updated)).ShouldBe(new CustomerProfileDto("Sami Ben Salah", "client@mail.tn", null));

        var empty = await ShopAsync(HttpMethod.Put, "fashion", "/account/me", new { fullName = "" }, customer.AccessToken);
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(empty, "fullName")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task The_first_address_is_the_default_and_a_new_default_replaces_it()
    {
        await MerchantAsync("fashion");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        var home = await AddAddressAsync(customer.AccessToken, Address());
        home.ShouldSatisfyAllConditions(
            a => a.IsDefault.ShouldBeTrue(), // first address
            a => a.Phone.ShouldBe("+21698123456"),
            a => a.Governorate.ShouldBe("Tunis"));

        var office = await AddAddressAsync(customer.AccessToken, Address("5 avenue Habib Bourguiba", "sfax", isDefault: true));
        office.Governorate.ShouldBe("Sfax"); // official spelling

        var list = await AddressesAsync(customer.AccessToken);
        list.Select(a => (a.Id, a.IsDefault)).ShouldBe(new[] { (office.Id, true), (home.Id, false) });

        // Editing an address and making it the default again.
        var edited = await ShopAsync(HttpMethod.Put, "fashion", $"/account/addresses/{home.Id}",
            Address("14 rue de Marseille", isDefault: true), customer.AccessToken);
        edited.StatusCode.ShouldBe(HttpStatusCode.OK, await edited.Content.ReadAsStringAsync());
        (await ReadAsync<CustomerAddressDto>(edited)).Street.ShouldBe("14 rue de Marseille");
        (await AddressesAsync(customer.AccessToken)).Single(a => a.IsDefault).Id.ShouldBe(home.Id);
    }

    [Test]
    public async Task Deleting_the_default_address_makes_another_one_the_default()
    {
        await MerchantAsync("fashion");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");
        var first = await AddAddressAsync(customer.AccessToken, Address());
        var second = await AddAddressAsync(customer.AccessToken, Address("Rue 2"));

        (await ShopAsync(HttpMethod.Delete, "fashion", $"/account/addresses/{first.Id}", token: customer.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await AddressesAsync(customer.AccessToken)).Single().ShouldSatisfyAllConditions(
            a => a.Id.ShouldBe(second.Id),
            a => a.IsDefault.ShouldBeTrue());
    }

    [Test]
    public async Task Address_fields_are_checked_per_field_and_limited_to_ten()
    {
        await MerchantAsync("fashion");
        var (customer, _) = await SignUpAsync("fashion", email: "client@mail.tn");

        var invalid = await ShopAsync(HttpMethod.Post, "fashion", "/account/addresses", new
        {
            fullName = "", phone = "123", street = "", city = "", governorate = "Paris", postalCode = "ABC",
        }, customer.AccessToken);

        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadAsync<HttpValidationProblemDetails>(invalid)).Errors;
        errors.Keys.ShouldBe(new[] { "fullName", "phone", "street", "city", "governorate", "postalCode" }, ignoreOrder: true);

        for (var i = 1; i <= 10; i++)
        {
            await AddAddressAsync(customer.AccessToken, Address($"Rue {i}"));
        }

        var eleventh = await ShopAsync(HttpMethod.Post, "fashion", "/account/addresses", Address("Rue 11"), customer.AccessToken);
        eleventh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(eleventh))!.ShouldContain("10 adresses");
    }

    [Test]
    public async Task A_customer_cannot_see_or_change_another_customers_addresses()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");
        var (amina, _) = await SignUpAsync("fashion", email: "amina@mail.tn");
        var (sami, _) = await SignUpAsync("fashion", email: "sami@mail.tn");
        var (decoCustomer, _) = await SignUpAsync("deco", email: "amina@mail.tn");
        var aminaHome = await AddAddressAsync(amina.AccessToken, Address());

        (await AddressesAsync(sami.AccessToken)).ShouldBeEmpty();
        (await ShopAsync(HttpMethod.Put, "fashion", $"/account/addresses/{aminaHome.Id}", Address("Volée"), sami.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ShopAsync(HttpMethod.Delete, "fashion", $"/account/addresses/{aminaHome.Id}", token: sami.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The same person's account in another shop does not see this shop's addresses either.
        (await AddressesAsync(decoCustomer.AccessToken, "deco")).ShouldBeEmpty();
        (await ShopAsync(HttpMethod.Delete, "deco", $"/account/addresses/{aminaHome.Id}", token: decoCustomer.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await AddressesAsync(amina.AccessToken)).Single().Street.ShouldBe("12 rue de Marseille"); // untouched
    }

    [Test]
    public async Task The_storefront_lists_the_24_governorates()
    {
        await MerchantAsync("fashion");

        var governorates = await ReadAsync<List<string>>(await ShopAsync(HttpMethod.Get, "fashion", "/governorates"));

        governorates.Count.ShouldBe(24);
        governorates.ShouldContain("Médenine");
    }

    [Test]
    public async Task A_forgotten_password_is_reset_with_a_code_and_old_sessions_are_closed()
    {
        await MerchantAsync("fashion");
        var (_, refresh) = await SignUpAsync("fashion", email: "client@mail.tn");
        Factory.Messages.Clear();

        var forgot = await ShopAsync(HttpMethod.Post, "fashion", "/auth/forgot-password", new { identifier = "Client@mail.tn" });
        forgot.StatusCode.ShouldBe(HttpStatusCode.OK);
        var message = Factory.Messages.Messages.Single();
        message.To.ShouldBe("client@mail.tn");
        message.Text.ShouldContain("Ma Boutique");
        var code = Factory.Messages.LastCodeFor("client@mail.tn");
        var wrongCode = code == "000000" ? "111111" : "000000";

        var wrong = await ShopAsync(HttpMethod.Post, "fashion", "/auth/reset-password",
            new { identifier = "client@mail.tn", code = wrongCode, newPassword = "Nouveau123", confirmPassword = "Nouveau123" });
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(wrong, "code")).Single().ShouldBe(CustomerResetPasswordCommandHandler.InvalidCodeMessage);

        var reset = await ShopAsync(HttpMethod.Post, "fashion", "/auth/reset-password",
            new { identifier = "client@mail.tn", code, newPassword = "Nouveau123", confirmPassword = "Nouveau123" });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        (await CustomerLoginAsync("fashion", "client@mail.tn")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CustomerLoginAsync("fashion", "client@mail.tn", "Nouveau123")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/refresh", cookie: refresh)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // A code works only once.
        (await ShopAsync(HttpMethod.Post, "fashion", "/auth/reset-password",
            new { identifier = "client@mail.tn", code, newPassword = "Autre1234", confirmPassword = "Autre1234" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_phone_customer_receives_the_code_by_sms()
    {
        await MerchantAsync("fashion");
        await SignUpAsync("fashion", phone: "98 123 456");
        Factory.Messages.Clear();

        var forgot = await ShopAsync(HttpMethod.Post, "fashion", "/auth/forgot-password", new { identifier = "98123456" });

        (await ReadAsync<CustomerForgotPasswordResponse>(forgot)).Channel.ToString().ShouldBe("Sms");
        Factory.Messages.Messages.Single().ShouldSatisfyAllConditions(
            m => m.Channel.ShouldBe("sms"),
            m => m.To.ShouldBe("+21698123456"));

        var reset = await ShopAsync(HttpMethod.Post, "fashion", "/auth/reset-password", new
        {
            identifier = "+216 98 123 456", code = Factory.Messages.LastCodeFor("+21698123456"),
            newPassword = "Nouveau123", confirmPassword = "Nouveau123",
        });
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Forgot_password_gives_the_same_answer_and_sends_nothing_for_someone_who_is_not_a_customer_here()
    {
        await MerchantAsync("fashion");
        await MerchantAsync("deco");
        await SignUpAsync("deco", email: "client@mail.tn"); // a customer of ANOTHER shop
        Factory.Messages.Clear();

        var known = await ShopAsync(HttpMethod.Post, "deco", "/auth/forgot-password", new { identifier = "client@mail.tn" });
        var knownAnswer = await ReadAsync<CustomerForgotPasswordResponse>(known);
        Factory.Messages.Clear();

        foreach (var identifier in new[] { "client@mail.tn", "inconnu@mail.tn", "owner@fashion.tn" })
        {
            var response = await ShopAsync(HttpMethod.Post, "fashion", "/auth/forgot-password", new { identifier });
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ReadAsync<CustomerForgotPasswordResponse>(response)).ShouldBe(knownAnswer);
        }

        Factory.Messages.Messages.ShouldBeEmpty();

        // The merchant "forgot password" does not reach customer accounts either.
        (await PostAsync("/api/v1/auth/forgot-password", new { identifier = "client@mail.tn" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        Factory.Messages.Messages.ShouldBeEmpty();
    }
}
