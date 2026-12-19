using System.Net;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Sign-up step 3: account + shop + Owner + trial, in one transaction (Phase 2.3).</summary>
public class ShopCreationApiTests : AuthApiTestBase
{
    [Test]
    public async Task Step_3_creates_the_account_the_shop_the_owner_and_the_trial_and_opens_a_session()
    {
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email: "amina@mail.tn");

        var response = await CompleteAsync(registrationId, ticket, subdomain: "  Fashion ", storeName: "Fashion Tunis");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var session = await ReadAsync<AuthSessionDto>(response);
        session.AccessToken.ShouldNotBeNullOrWhiteSpace();
        session.User.FullName.ShouldBe("Amina Ben Ali");
        session.User.Email.ShouldBe("amina@mail.tn");
        session.User.IsSuperAdmin.ShouldBeFalse();
        session.Store.ShouldNotBeNull();
        session.Store.Subdomain.ShouldBe("fashion");
        session.Store.Role.ShouldBe(StoreRole.Owner);
        session.Store.Permissions.Count.ShouldBe(Permissions.All.Count);

        var cookie = RefreshSetCookie(response);
        cookie.ShouldNotBeNull();
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api/v1/auth", Case.Insensitive);

        await using var db = CreateContext(storeId: null);
        var user = await db.Users.SingleAsync();
        user.Kind.ShouldBe(UserKind.Staff);
        user.EmailConfirmed.ShouldBeTrue();
        user.PasswordHash.ShouldNotBeNullOrEmpty();

        var store = await db.Stores.SingleAsync();
        store.Name.ShouldBe("Fashion Tunis");
        store.Currency.ShouldBe("TND");

        await using var shop = CreateContext(store.Id);
        var owner = await shop.StoreMembers.SingleAsync();
        owner.UserId.ShouldBe(user.Id);
        owner.Role.ShouldBe(StoreRole.Owner);
        owner.Status.ShouldBe(MemberStatus.Active);

        var trial = await shop.Subscriptions.SingleAsync();
        trial.Status.ShouldBe(SubscriptionStatus.Trial);
        trial.PlanId.ShouldBeNull();
        trial.TrialEndsAt!.Value.ShouldBe(Factory.Clock.Now + TrialPolicy.Duration, TimeSpan.FromSeconds(5));

        var pending = await db.PendingRegistrations.SingleAsync();
        pending.CompletedAt.ShouldNotBeNull();
        pending.TicketHash.ShouldBeNull();
        pending.PasswordHash.ShouldBeEmpty();
    }

    [Test]
    public async Task The_ticket_works_only_once()
    {
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email: "amina@mail.tn");
        (await CompleteAsync(registrationId, ticket, "fashion")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var again = await CompleteAsync(registrationId, ticket, "fashion-2");

        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(again, "registrationTicket")).ShouldNotBeEmpty();
        await using var db = CreateContext(storeId: null);
        (await db.Stores.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_wrong_or_expired_ticket_is_refused()
    {
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email: "amina@mail.tn");

        var wrong = await CompleteAsync(registrationId, "forged-ticket", "fashion");
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        Factory.Clock.Now += RegistrationPolicy.TicketLifetime;
        var expired = await CompleteAsync(registrationId, ticket, "fashion");
        expired.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(expired, "registrationTicket")).ShouldNotBeEmpty();

        await using var db = CreateContext(storeId: null);
        (await db.Users.CountAsync()).ShouldBe(0);
    }

    [TestCase("www")]
    [TestCase("ab")]
    [TestCase("ma boutique")]
    [TestCase("-shop")]
    public async Task Invalid_or_reserved_subdomains_are_refused(string subdomain)
    {
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email: "amina@mail.tn");

        var response = await CompleteAsync(registrationId, ticket, subdomain);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "subdomain")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_taken_subdomain_is_refused_and_nothing_is_created()
    {
        await RegisterMerchantAsync("fashion", email: "first@mail.tn");
        var (registrationId, ticket) = await VerifiedRegistrationAsync(email: "second@mail.tn");

        var response = await CompleteAsync(registrationId, ticket, "FASHION");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "subdomain")).ShouldContain("Ce sous-domaine est déjà utilisé. Choisissez-en un autre.");

        await using var db = CreateContext(storeId: null);
        (await db.Users.CountAsync()).ShouldBe(1);
        (await db.Stores.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Two_merchants_racing_for_the_same_subdomain_leave_exactly_one_complete_shop()
    {
        var first = await VerifiedRegistrationAsync(email: "first@mail.tn");
        var second = await VerifiedRegistrationAsync(email: "second@mail.tn");

        var responses = await Task.WhenAll(
            CompleteAsync(first.RegistrationId, first.Ticket, "fashion"),
            CompleteAsync(second.RegistrationId, second.Ticket, "fashion"));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(1);

        // The loser's transaction was rolled back: no orphan account, shop or membership.
        await using var db = CreateContext(storeId: null);
        (await db.Users.CountAsync()).ShouldBe(1);
        (await db.Stores.CountAsync()).ShouldBe(1);
        var storeId = (await db.Stores.SingleAsync()).Id;
        await using var shop = CreateContext(storeId);
        (await shop.StoreMembers.CountAsync()).ShouldBe(1);
        (await shop.Subscriptions.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_merchant_who_signed_up_by_phone_gets_a_phone_account()
    {
        var (session, _) = await RegisterMerchantAsync("souk", phone: "98 123 456");

        session.User.Phone.ShouldBe("+21698123456");
        session.User.Email.ShouldBeNull();

        await using var db = CreateContext(storeId: null);
        var user = await db.Users.SingleAsync();
        user.PhoneNumberConfirmed.ShouldBeTrue();
        user.UserName.ShouldBe("+21698123456");
    }
}
