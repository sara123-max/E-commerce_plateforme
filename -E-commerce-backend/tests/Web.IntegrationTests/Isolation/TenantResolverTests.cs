using System.Security.Claims;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Tenancy;
using CleanArchitecture.Web.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// The current shop is resolved server-side: a store_id claim is never trusted alone,
/// it must match an ACTIVE membership or a NON-BLOCKED customer account (CLAUDE.md §5).
/// </summary>
public class TenantResolverTests : PostgresTestBase
{
    private ShopData _shopA = null!;
    private ShopData _shopB = null!;

    [SetUp]
    public async Task CreateTwoShops()
    {
        // The fixture object is reused by every test: the clock is put back at the start of each one.
        _clock.Now = Now;
        _shopA = await CreateShopAsync("boutique-a");
        _shopB = await CreateShopAsync("boutique-b");
    }

    /// <summary>The shops' trials start at <see cref="PostgresTestBase.Now"/>; the clock can be moved.</summary>
    private readonly TestTimeProvider _clock = new(Now);

    private async Task<TenantResolution> ResolveAsync(string host, ClaimsPrincipal user)
    {
        await using var context = CreateContext(storeId: null);
        var resolver = new TenantResolver(context, Options.Create(new TenancyOptions { RootDomains = ["localhost"] }), _clock);
        return await resolver.ResolveAsync(host, user, CancellationToken.None);
    }

    private static ClaimsPrincipal SignedIn(string userId, string storeIdClaim) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(TenantClaimTypes.StoreId, storeIdClaim)],
            authenticationType: "Test"));

    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    [Test]
    public async Task An_active_member_gets_the_shop_of_their_token()
    {
        var result = await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, _shopA.StoreId.ToString()));

        // The member's role comes from the database (here the shop's Owner), never from the token.
        result.ShouldBe(new TenantResolution(TenantResolutionStatus.Resolved, _shopA.StoreId, StoreRole.Owner));
    }

    [Test]
    public async Task A_token_for_a_shop_the_user_does_not_belong_to_is_refused()
    {
        var result = await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, _shopB.StoreId.ToString()));

        result.Status.ShouldBe(TenantResolutionStatus.Forbidden);
    }

    [TestCase("abc")]
    [TestCase("-1")]
    [TestCase("0")]
    public async Task A_malformed_shop_claim_is_refused(string claim)
    {
        var result = await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, claim));

        result.Status.ShouldBe(TenantResolutionStatus.Forbidden);
    }

    [Test]
    public async Task A_disabled_member_is_refused()
    {
        var staffId = Guid.NewGuid().ToString();
        await using (var platform = CreateContext(storeId: null))
        {
            platform.Users.Add(NewUser(staffId, "staff@a.tn", "staff@a.tn", UserKind.Staff));
            await platform.SaveChangesAsync();
        }

        await using (var shop = CreateContext(_shopA.StoreId))
        {
            var member = StoreMember.Invite(staffId, StoreRole.OrderManager, Now);
            member.AcceptInvitation(Now);
            member.Disable();
            shop.StoreMembers.Add(member);
            await shop.SaveChangesAsync();
        }

        var result = await ResolveAsync("localhost", SignedIn(staffId, _shopA.StoreId.ToString()));

        result.Status.ShouldBe(TenantResolutionStatus.Forbidden);
    }

    [Test]
    public async Task A_customer_is_accepted_until_blocked()
    {
        var principal = SignedIn(_shopA.CustomerUserId, _shopA.StoreId.ToString());
        (await ResolveAsync("boutique-a.localhost", principal)).Status.ShouldBe(TenantResolutionStatus.Resolved);

        await using (var shop = CreateContext(_shopA.StoreId))
        {
            (await shop.Customers.SingleAsync()).Block("test");
            await shop.SaveChangesAsync();
        }

        (await ResolveAsync("boutique-a.localhost", principal)).Status.ShouldBe(TenantResolutionStatus.Forbidden);
    }

    [Test]
    public async Task The_storefront_subdomain_selects_the_shop_for_anonymous_visitors()
    {
        var result = await ResolveAsync("boutique-b.localhost", Anonymous);

        result.ShouldBe(new TenantResolution(TenantResolutionStatus.Resolved, _shopB.StoreId));
    }

    [Test]
    public async Task A_token_of_shop_A_cannot_be_used_on_the_storefront_of_shop_B()
    {
        var result = await ResolveAsync("boutique-b.localhost", SignedIn(_shopA.CustomerUserId, _shopA.StoreId.ToString()));

        result.Status.ShouldBe(TenantResolutionStatus.Forbidden);
    }

    [Test]
    public async Task An_unknown_subdomain_is_not_found()
    {
        (await ResolveAsync("inconnue.localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.StoreNotFound);
    }

    [Test]
    public async Task A_suspended_shop_is_unavailable()
    {
        await using (var platform = CreateContext(storeId: null))
        {
            var store = await platform.Stores.SingleAsync(s => s.Id == _shopB.StoreId);
            store.Suspend("Impayé", "admin-1", Now);
            await platform.SaveChangesAsync();
        }

        (await ResolveAsync("boutique-b.localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.StoreUnavailable);
    }

    [Test]
    public async Task A_shop_whose_trial_is_over_is_unavailable_until_a_plan_is_paid()
    {
        _clock.Now = Now.AddDays(15); // trial = 14 days

        (await ResolveAsync("boutique-b.localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.StoreUnavailable);
        // Its customers cannot use the storefront either.
        (await ResolveAsync("boutique-a.localhost", SignedIn(_shopA.CustomerUserId, _shopA.StoreId.ToString())))
            .Status.ShouldBe(TenantResolutionStatus.StoreUnavailable);
    }

    [Test]
    public async Task A_paid_subscription_keeps_the_storefront_open_after_the_trial()
    {
        await using (var shop = CreateContext(_shopB.StoreId))
        {
            var plan = Plan.Create("Starter", 110m, 1100m, maxProducts: 100, maxUsers: 2, sortOrder: 1);
            await using (var platform = CreateContext(storeId: null))
            {
                platform.Plans.Add(plan);
                await platform.SaveChangesAsync();
            }

            // D41: a request is a new row; the trial ends when the payment is confirmed (day 10).
            var request = Subscription.Request(await shop.Plans.SingleAsync(p => p.Id == plan.Id), BillingPeriod.Monthly, _shopB.OwnerUserId, Now);
            shop.Subscriptions.Add(request);
            (await shop.Subscriptions.SingleAsync(s => s.Status == SubscriptionStatus.Trial)).EndTrialEarly(Now.AddDays(10));
            // Any existing account will do for this test (the column points to a real user).
            request.ConfirmPayment(_shopB.OwnerUserId, Now.AddDays(10), Now.AddDays(10), 110m, note: null);
            await shop.SaveChangesAsync();
        }

        _clock.Now = Now.AddDays(20); // trial over, paid month running

        (await ResolveAsync("boutique-b.localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.Resolved);
    }

    [Test]
    public async Task The_platform_itself_has_no_shop()
    {
        (await ResolveAsync("localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.NoTenant);
    }

    [Test]
    public async Task The_team_of_a_suspended_shop_is_resolved_as_suspended()
    {
        await using (var platform = CreateContext(storeId: null))
        {
            (await platform.Stores.SingleAsync(s => s.Id == _shopA.StoreId)).Suspend("Impayé", "admin-1", Now);
            await platform.SaveChangesAsync();
        }

        var result = await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, _shopA.StoreId.ToString()));

        result.ShouldSatisfyAllConditions(
            r => r.Status.ShouldBe(TenantResolutionStatus.Resolved),
            r => r.Role.ShouldBe(StoreRole.Owner),
            r => r.Access.ShouldBe(ShopAccess.Suspended));
    }

    [Test]
    public async Task The_team_works_while_the_trial_runs_then_reads_only()
    {
        (await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, _shopA.StoreId.ToString())))
            .Access.ShouldBe(ShopAccess.Full);

        _clock.Now = Now.AddDays(15); // trial = 14 days (D39)

        (await ResolveAsync("localhost", SignedIn(_shopA.OwnerUserId, _shopA.StoreId.ToString())))
            .Access.ShouldBe(ShopAccess.ReadOnly);
    }

    [Test]
    public async Task A_pending_request_does_not_close_the_storefront_during_the_trial()
    {
        await using (var shop = CreateContext(_shopB.StoreId))
        {
            var plan = Plan.Create("Starter", 110m, 1100m, maxProducts: 100, maxUsers: 2, sortOrder: 1);
            await using (var platform = CreateContext(storeId: null))
            {
                platform.Plans.Add(plan);
                await platform.SaveChangesAsync();
            }

            shop.Subscriptions.Add(Subscription.Request(
                await shop.Plans.SingleAsync(p => p.Id == plan.Id), BillingPeriod.Monthly, _shopB.OwnerUserId, Now));
            await shop.SaveChangesAsync();
        }

        (await ResolveAsync("boutique-b.localhost", Anonymous)).Status.ShouldBe(TenantResolutionStatus.Resolved);
    }
}
