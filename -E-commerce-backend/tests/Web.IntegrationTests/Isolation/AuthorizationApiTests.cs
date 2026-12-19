using System.Net;
using System.Net.Http.Headers;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// RBAC and tenant security through the real API (Phase 2, brief §5, §6, §10): permissions are checked
/// in the CURRENT shop, from the database, and nothing sent by the client can switch shops.
/// </summary>
public class AuthorizationApiTests : AuthApiTestBase
{
    private const string MembersPath = "/api/v1/store/members";

    [Test]
    public async Task The_owner_can_manage_the_staff_of_their_own_shop()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");

        var response = await GetWithTokenAsync(MembersPath, owner.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var members = await ReadAsync<List<StoreMemberDto>>(response);
        members.Single().ShouldSatisfyAllConditions(
            m => m.Role.ShouldBe(StoreRole.Owner),
            m => m.Email.ShouldBe("owner@mail.tn"),
            m => m.FullName.ShouldBe("Amina Ben Ali"));
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.OK)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Staff_permissions_are_respected(StoreRole role, HttpStatusCode expected)
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");
        await CreateStaffMemberAsync(owner.Store!.Id, "staff@mail.tn", role);
        var staff = await LoginSessionAsync("staff@mail.tn");

        staff.Store!.Role.ShouldBe(role);
        (await GetWithTokenAsync(MembersPath, staff.AccessToken)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task Request_parameters_and_headers_cannot_switch_to_another_shop()
    {
        var (ownerA, _) = await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        var (ownerB, _) = await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{MembersPath}?storeId={ownerB.Store!.Id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerA.AccessToken);
        request.Headers.Add("X-Store-Id", ownerB.Store.Id.ToString());
        request.Headers.Add("X-Tenant-Id", ownerB.Store.Id.ToString());

        var response = await Client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var members = await ReadAsync<List<StoreMemberDto>>(response);
        members.ShouldAllBe(m => m.Email == "a@mail.tn"); // shop A only, whatever the client says
    }

    [Test]
    public async Task A_member_disabled_after_login_is_refused_on_the_next_request()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");
        await CreateStaffMemberAsync(owner.Store!.Id, "admin@mail.tn", StoreRole.Administrator);
        var admin = await LoginSessionAsync("admin@mail.tn");
        (await GetWithTokenAsync(MembersPath, admin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using (var shop = CreateContext(owner.Store.Id))
        {
            var member = await shop.StoreMembers.SingleAsync(m => m.Role == StoreRole.Administrator);
            member.Disable();
            await shop.SaveChangesAsync();
        }

        // Same, still unexpired access token: refused, because the membership is re-checked on every request.
        (await GetWithTokenAsync(MembersPath, admin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_super_admin_sees_every_shop_and_needs_a_support_access_to_enter_one()
    {
        await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");
        await CreatePlatformAdminAsync("admin@tunishop.tn");
        var superAdmin = await LoginSessionAsync("admin@tunishop.tn");

        var stores = await GetWithTokenAsync("/api/v1/admin/stores", superAdmin.AccessToken);
        stores.StatusCode.ShouldBe(HttpStatusCode.OK, await stores.Content.ReadAsStringAsync());
        // Phase 6 (US-059): a page of shops (search, filters, sort).
        (await ReadAsync<PagedResult<AdminStoreDto>>(stores)).Items.Select(s => s.Subdomain)
            .ShouldBe(new[] { "boutique-b", "boutique-a" }, ignoreOrder: true);

        // The normal Super Admin token has no shop: entering one needs a support access (AdminStoreAccessApiTests).
        (await GetWithTokenAsync(MembersPath, superAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_shop_owner_cannot_use_the_super_admin_endpoints()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");

        (await GetWithTokenAsync("/api/v1/admin/stores", owner.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetWithTokenAsync("/api/v1/admin/stores", accessToken: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Anonymous_visitors_cannot_read_shop_data()
    {
        await RegisterMerchantAsync("fashion", email: "owner@mail.tn");

        (await GetWithTokenAsync(MembersPath, accessToken: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
