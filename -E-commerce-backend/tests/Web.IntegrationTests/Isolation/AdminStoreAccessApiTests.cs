using System.Net;
using CleanArchitecture.Application.Features.Account;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Super Admin support access (decision D19, spec 4.3.2 "Accès total à toutes les fonctionnalités"):
/// the Super Admin can enter any shop with the Owner's permissions, and every step is in the audit log.
/// </summary>
public class AdminStoreAccessApiTests : AuthApiTestBase
{
    private const string AdminEmail = "admin@tunishop.tn";
    private const string MembersPath = "/api/v1/store/members";

    private static string AccessPath(int storeId) => $"/api/v1/admin/stores/{storeId}/access";

    private async Task<string> SuperAdminTokenAsync()
    {
        await CreatePlatformAdminAsync(AdminEmail);
        return (await LoginSessionAsync(AdminEmail)).AccessToken;
    }

    private async Task<HttpResponseMessage> PostWithTokenAsync(string path, string? accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (accessToken is not null)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await Client.SendAsync(request);
    }

    [Test]
    public async Task The_super_admin_can_enter_any_shop_with_the_owner_permissions()
    {
        await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        var (ownerB, _) = await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");
        var adminToken = await SuperAdminTokenAsync();

        var response = await PostWithTokenAsync(AccessPath(ownerB.Store!.Id), adminToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Headers.Contains("Set-Cookie").ShouldBeFalse(); // no refresh token for a support access
        var access = await ReadAsync<StoreAccessDto>(response);
        access.Store.ShouldSatisfyAllConditions(
            s => s.Id.ShouldBe(ownerB.Store.Id),
            s => s.Role.ShouldBe(StoreRole.Owner),
            s => s.IsPlatformAccess.ShouldBeTrue(),
            s => s.Permissions.ShouldBe(Permissions.All.Order(StringComparer.Ordinal), ignoreOrder: true));

        // Sees shop B's staff, and only shop B's.
        var members = await GetWithTokenAsync(MembersPath, access.AccessToken);
        members.StatusCode.ShouldBe(HttpStatusCode.OK, await members.Content.ReadAsStringAsync());
        (await ReadAsync<List<StoreMemberDto>>(members)).Single().Email.ShouldBe("b@mail.tn");

        var me = await ReadAsync<MeDto>(await GetWithTokenAsync("/api/v1/account/me", access.AccessToken));
        me.User.IsSuperAdmin.ShouldBeTrue();
        me.Store!.IsPlatformAccess.ShouldBeTrue();
    }

    [Test]
    public async Task Opening_the_access_and_every_request_are_written_to_the_audit_log()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");
        var adminToken = await SuperAdminTokenAsync();
        var storeId = owner.Store!.Id;

        var access = await ReadAsync<StoreAccessDto>(await PostWithTokenAsync(AccessPath(storeId), adminToken));
        await GetWithTokenAsync(MembersPath, access.AccessToken);

        await using var db = CreateContext(storeId: null);
        var adminId = await db.Users.Where(u => u.Email == AdminEmail).Select(u => u.Id).SingleAsync();
        var logs = await db.AuditLogs.Where(a => a.Action.StartsWith("Admin.")).OrderBy(a => a.Id).ToListAsync();

        logs.Count.ShouldBe(2);
        logs[0].ShouldSatisfyAllConditions(
            l => l.Action.ShouldBe(AuditActions.PlatformAdminStoreAccess),
            l => l.StoreId.ShouldBe(storeId),
            l => l.UserId.ShouldBe(adminId),
            l => l.UserName.ShouldBe(AdminEmail));
        logs[1].ShouldSatisfyAllConditions(
            l => l.Action.ShouldBe(AuditActions.PlatformAdminRequest),
            l => l.StoreId.ShouldBe(storeId),
            l => l.UserId.ShouldBe(adminId),
            l => l.NewValues.ShouldNotBeNull().ShouldContain(MembersPath));
    }

    [Test]
    public async Task Normal_shop_requests_are_not_audited_as_admin_requests()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");

        await GetWithTokenAsync(MembersPath, owner.AccessToken);

        await using var db = CreateContext(storeId: null);
        (await db.AuditLogs.AnyAsync(a => a.Action == AuditActions.PlatformAdminRequest)).ShouldBeFalse();
    }

    [Test]
    public async Task Removing_the_super_admin_role_ends_the_access_immediately()
    {
        var (owner, _) = await RegisterMerchantAsync("fashion", email: "owner@mail.tn");
        var adminToken = await SuperAdminTokenAsync();
        var access = await ReadAsync<StoreAccessDto>(await PostWithTokenAsync(AccessPath(owner.Store!.Id), adminToken));

        await using (var db = CreateContext(storeId: null))
        {
            await db.UserRoles.ExecuteDeleteAsync();
        }

        // Same unexpired token: refused, the role is re-read from the database on every request.
        (await GetWithTokenAsync(MembersPath, access.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_shop_owner_cannot_enter_another_shop()
    {
        var (ownerA, _) = await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        var (ownerB, _) = await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");

        (await PostWithTokenAsync(AccessPath(ownerB.Store!.Id), ownerA.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PostWithTokenAsync(AccessPath(ownerB.Store.Id), accessToken: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_unknown_shop_returns_not_found()
    {
        var adminToken = await SuperAdminTokenAsync();

        (await PostWithTokenAsync(AccessPath(999999), adminToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
