using System.Net;
using CleanArchitecture.Application.Features.Account;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Auth.Login;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Identity;
using CleanArchitecture.Web.IntegrationTests.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Login, JWT, refresh rotation, logout and tenant checks through the real API (Phase 2.4).</summary>
public class LoginApiTests : AuthApiTestBase
{
    private const string Email = "amina@mail.tn";

    [Test]
    public async Task Login_with_email_opens_the_owner_shop_and_me_shows_it()
    {
        var (created, _) = await RegisterMerchantAsync("fashion", email: Email);

        var response = await LoginAsync("  AMINA@mail.tn ");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var session = await ReadAsync<AuthSessionDto>(response);
        session.Store!.Id.ShouldBe(created.Store!.Id);
        session.Store.Role.ShouldBe(StoreRole.Owner);
        RefreshSetCookie(response).ShouldNotBeNull();

        var me = await GetWithTokenAsync("/api/v1/account/me", session.AccessToken);
        me.StatusCode.ShouldBe(HttpStatusCode.OK, await me.Content.ReadAsStringAsync());
        var meDto = await ReadAsync<MeDto>(me);
        meDto.User.Email.ShouldBe(Email);
        meDto.Store!.Subdomain.ShouldBe("fashion");
        meDto.Store.Role.ShouldBe(StoreRole.Owner);
        meDto.Store.Permissions.ShouldContain(Permissions.SubscriptionManage);
    }

    [Test]
    public async Task Login_with_a_phone_number_works_in_any_format()
    {
        await RegisterMerchantAsync("souk", phone: "+216 98 123 456");

        var response = await LoginAsync("98123456");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task A_wrong_password_and_an_unknown_account_get_exactly_the_same_answer()
    {
        await RegisterMerchantAsync("fashion", email: Email);

        var wrongPassword = await LoginAsync(Email, "Mauvais1motdepasse");
        var unknownAccount = await LoginAsync("nobody@mail.tn");

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownAccount.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemDetailAsync(wrongPassword)).ShouldBe(LoginCommandHandler.InvalidCredentialsMessage);
        (await ProblemDetailAsync(unknownAccount)).ShouldBe(LoginCommandHandler.InvalidCredentialsMessage);
        RefreshSetCookie(wrongPassword).ShouldBeNull();
    }

    [Test]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        await RegisterMerchantAsync("fashion", email: Email);

        for (var i = 0; i < 5; i++)
        {
            (await LoginAsync(Email, "Mauvais1motdepasse")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var rightPasswordButLocked = await LoginAsync(Email);

        rightPasswordButLocked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_unverified_sign_up_cannot_log_in()
    {
        (await PostAsync("/api/v1/auth/register", new { email = Email, password = DefaultPassword, confirmPassword = DefaultPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await LoginAsync(Email)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_disabled_account_cannot_log_in()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        await using (var db = CreateContext(storeId: null))
        {
            await db.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDisabled, true));
        }

        var response = await LoginAsync(Email);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemDetailAsync(response)).ShouldBe("Ce compte est désactivé.");
    }

    [Test]
    public async Task An_account_without_an_active_shop_cannot_log_in()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        await DisableAllMembershipsAsync();

        var response = await LoginAsync(Email);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Refresh_rotates_the_token_and_a_replayed_token_closes_every_session()
    {
        var (_, firstToken) = await RegisterMerchantAsync("fashion", email: Email);

        var refreshed = await PostWithRefreshCookieAsync("/api/v1/auth/refresh", firstToken);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK, await refreshed.Content.ReadAsStringAsync());
        var secondToken = RefreshTokenFrom(refreshed);
        secondToken.ShouldNotBe(firstToken);
        (await ReadAsync<AuthSessionDto>(refreshed)).Store!.Role.ShouldBe(StoreRole.Owner);

        // Someone replays the old token (stolen copy): refused, and the legitimate new token dies too.
        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", firstToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", secondToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Logout_closes_the_session_and_deletes_the_cookie()
    {
        var (_, token) = await RegisterMerchantAsync("fashion", email: Email);

        var logout = await PostWithRefreshCookieAsync("/api/v1/auth/logout", token);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        RefreshSetCookie(logout).ShouldNotBeNull(); // expiring cookie = deletion
        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase(null)]
    [TestCase("not-a-real-token")]
    public async Task Refresh_without_a_valid_cookie_is_refused(string? token)
    {
        var response = await PostWithRefreshCookieAsync("/api/v1/auth/refresh", token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ProblemDetailAsync(response)).ShouldBe(RefreshSessionCommandHandler.ExpiredMessage);
    }

    [Test]
    public async Task Refresh_stops_working_when_the_membership_is_disabled()
    {
        var (_, token) = await RegisterMerchantAsync("fashion", email: Email);
        await DisableAllMembershipsAsync();

        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase(null)]
    [TestCase("garbage.token.value")]
    public async Task Me_requires_a_valid_access_token(string? accessToken)
    {
        (await GetWithTokenAsync("/api/v1/account/me", accessToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_expired_access_token_is_refused()
    {
        await RegisterMerchantAsync("fashion", email: Email);

        Factory.Clock.Now = DateTimeOffset.UtcNow.AddHours(-1); // token issued an hour ago = expired now
        var session = await ReadAsync<AuthSessionDto>(await LoginAsync(Email));
        Factory.Clock.Now = DateTimeOffset.UtcNow;

        (await GetWithTokenAsync("/api/v1/account/me", session.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_forged_store_claim_cannot_open_another_shop()
    {
        var (shopA, _) = await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        var (shopB, _) = await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");

        // A token correctly signed, for user A, but claiming shop B (e.g. a tampered client or a leaked key test).
        var forged = new JwtAccessTokenService(
                Options.Create(new JwtOptions { SigningKey = TestWebApplicationFactory.JwtSigningKey }),
                TimeProvider.System)
            .Create(shopA.User.Id, shopB.Store!.Id, []);

        var response = await GetWithTokenAsync("/api/v1/account/me", forged.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Memberships_list_only_the_users_own_shops()
    {
        var (shopA, _) = await RegisterMerchantAsync("boutique-a", email: "a@mail.tn");
        await RegisterMerchantAsync("boutique-b", email: "b@mail.tn");

        var response = await GetWithTokenAsync("/api/v1/account/memberships", shopA.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var memberships = await ReadAsync<List<MembershipDto>>(response);
        memberships.Count.ShouldBe(1);
        memberships[0].Subdomain.ShouldBe("boutique-a");
        memberships[0].IsCurrent.ShouldBeTrue();
    }

    [Test]
    public async Task The_super_admin_logs_in_without_a_shop_and_is_not_an_owner()
    {
        await CreateSuperAdminAsync("admin@tunishop.tn", DefaultPassword);

        var response = await LoginAsync("admin@tunishop.tn");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var session = await ReadAsync<AuthSessionDto>(response);
        session.User.IsSuperAdmin.ShouldBeTrue();
        session.Store.ShouldBeNull();

        var me = await ReadAsync<MeDto>(await GetWithTokenAsync("/api/v1/account/me", session.AccessToken));
        me.Store.ShouldBeNull();
    }

    private async Task DisableAllMembershipsAsync()
    {
        await using var db = CreateContext(storeId: null);
        // Raw SQL on purpose: the domain forbids disabling an Owner, but we must simulate a lost access.
        await db.Database.ExecuteSqlRawAsync("UPDATE \"StoreMembers\" SET \"Status\" = 'Disabled'");
    }

    private static async Task CreateSuperAdminAsync(string email, string password)
    {
        await using var db = CreateContext(storeId: null);

        var admin = NewUser(Guid.NewGuid().ToString(), email, email, UserKind.PlatformAdmin);
        admin.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(admin, password);
        var role = new IdentityRole(Roles.SuperAdmin) { NormalizedName = Roles.SuperAdmin.ToUpperInvariant() };

        db.Users.Add(admin);
        db.Roles.Add(role);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = admin.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
    }
}
