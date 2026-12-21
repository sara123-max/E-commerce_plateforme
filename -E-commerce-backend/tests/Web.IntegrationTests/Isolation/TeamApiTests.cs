using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Staff invitations and team management (US-010…012, D52, D53) through the real API on the test database:
/// secure single-use links, acceptance with a new or an existing account, seats of the plan, the Owner protected,
/// the Administrator limited, immediate loss of access, shop isolation, and the switch-shop endpoint.
/// </summary>
public partial class TeamApiTests : SaasApiTestBase
{
    private const string Team = "/api/v1/store/team";
    private const string Invitations = "/api/v1/store/team/invitations";

    // ---------------------------------------------------------------- helpers

    private Task<HttpResponseMessage> InviteAsync(string token, string contact, string role = "ProductManager") =>
        SendAsync(HttpMethod.Post, Invitations, token, new { contact, role });

    private async Task<TeamInvitationDto> InvitedAsync(string token, string contact, string role = "ProductManager")
    {
        var response = await InviteAsync(token, contact, role);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<TeamInvitationDto>(response);
    }

    private async Task<TeamDto> TeamAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, Team, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<TeamDto>(response);
    }

    /// <summary>The token of the last invitation link sent to <paramref name="to"/> (read from the captured message).</summary>
    private string LinkTokenFor(string to)
    {
        var text = Factory.Messages.Messages.Last(m => m.To == to).Text;
        var match = LinkToken().Match(text);
        match.Success.ShouldBeTrue($"No invitation link in: {text}");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private Task<HttpResponseMessage> LookupAsync(string token) => PostAsync("/api/v1/auth/invitations/lookup", new { token });

    private Task<HttpResponseMessage> AcceptAsync(string token, string? fullName = "Sami Trabelsi", string password = DefaultPassword) =>
        PostAsync("/api/v1/auth/invitations/accept", new { token, fullName, password });

    private static async Task<int> InvitationRowsAsync(int storeId)
    {
        await using var shop = CreateContext(storeId);
        return await shop.StaffInvitations.CountAsync();
    }

    private static async Task<StoreMember?> MemberAsync(int storeId, string userId)
    {
        await using var shop = CreateContext(storeId);
        return await shop.StoreMembers.SingleOrDefaultAsync(m => m.UserId == userId);
    }

    private async Task<HttpResponseMessage> SwitchAsync(string accessToken, string refreshToken, int storeId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/switch-store");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("Cookie", $"{RefreshCookieName}={refreshToken}");
        request.Content = JsonContent.Create(new { storeId }, options: Json);
        return await Client.SendAsync(request);
    }

    [GeneratedRegex(@"#token=([A-Za-z0-9_\-%]+)")]
    private static partial Regex LinkToken();

    // ---------------------------------------------------------------- invitation and delivery

    [Test]
    public async Task The_owner_invites_by_email_and_only_the_hash_of_the_link_token_is_stored()
    {
        var shop = await MerchantAsync("fashion");

        var invitation = await InvitedAsync(shop.Token, "  Sami@Mail.TN ");

        invitation.ShouldSatisfyAllConditions(
            i => i.Contact.ShouldBe("sami@mail.tn"),
            i => i.Channel.ShouldBe(VerificationChannel.Email),
            i => i.Role.ShouldBe(StoreRole.ProductManager),
            i => i.Status.ShouldBe(InvitationStatus.Pending),
            i => i.ExpiresAt.ShouldBe(i.InvitedAt.AddDays(7)));

        var message = Factory.Messages.Messages.Single(m => m.To == "sami@mail.tn");
        message.Channel.ShouldBe("email");
        message.Text.ShouldContain("http://app.test/invitation#token=");
        var token = LinkTokenFor("sami@mail.tn");

        await using var db = CreateContext(shop.StoreId);
        var row = await db.StaffInvitations.SingleAsync();
        row.TokenHash.ShouldBe(SecureTokens.Hash(token));
        row.TokenHash.ShouldNotBe(token);

        // Never the token in the audit log.
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.InvitationSent);
        audit.StoreId.ShouldBe(shop.StoreId);
        (audit.NewValues ?? string.Empty).ShouldNotContain(token);
        (audit.NewValues ?? string.Empty).ShouldNotContain("sami@mail.tn"); // masked contact only
    }

    [Test]
    public async Task An_invitation_by_phone_is_sent_by_SMS_to_the_normalised_number()
    {
        var shop = await MerchantAsync("fashion");

        var invitation = await InvitedAsync(shop.Token, "98 123 456", "OrderManager");

        invitation.Contact.ShouldBe("+21698123456");
        invitation.Channel.ShouldBe(VerificationChannel.Sms);
        Factory.Messages.Messages.Single(m => m.To == "+21698123456").Channel.ShouldBe("sms");
    }

    [TestCase("pas-un-contact", "contact")]
    [TestCase("", "contact")]
    public async Task An_invalid_contact_is_refused(string contact, string field)
    {
        var shop = await MerchantAsync("fashion");

        var response = await InviteAsync(shop.Token, contact);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, field)).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Nobody_can_be_invited_as_owner()
    {
        var shop = await MerchantAsync("fashion");

        var response = await InviteAsync(shop.Token, "sami@mail.tn", "Owner");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "role")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task When_the_message_cannot_be_sent_nothing_is_saved()
    {
        var shop = await MerchantAsync("fashion");
        Factory.Messages.FailNext(1);

        var response = await InviteAsync(shop.Token, "sami@mail.tn");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await InvitationRowsAsync(shop.StoreId)).ShouldBe(0);
        (await TeamAsync(shop.Token)).Seats.Used.ShouldBe(1);

        await using var db = CreateContext(storeId: null);
        (await db.AuditLogs.AnyAsync(a => a.Action == AuditActions.InvitationSent)).ShouldBeFalse();
    }

    [Test]
    public async Task A_person_already_in_the_team_or_already_invited_cannot_be_invited_again()
    {
        var shop = await MerchantAsync("fashion");
        await CreateStaffMemberAsync(shop.StoreId, "vendeur@mail.tn", StoreRole.ProductManager);

        (await InviteAsync(shop.Token, "owner@fashion.tn")).StatusCode.ShouldBe(HttpStatusCode.Conflict); // the Owner himself
        (await InviteAsync(shop.Token, "VENDEUR@mail.tn")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Only_one_invitation_can_be_pending_per_contact()
    {
        var shop = await MerchantAsync("fashion");
        await InvitedAsync(shop.Token, "sami@mail.tn");

        var again = await InviteAsync(shop.Token, "sami@mail.tn", "OrderManager");

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await InvitationRowsAsync(shop.StoreId)).ShouldBe(1);
    }

    // ---------------------------------------------------------------- seats (plan limit)

    [Test]
    public async Task A_pending_invitation_holds_a_seat_and_the_limit_is_enforced()
    {
        var shop = await MerchantAsync("fashion"); // trial: 2 users, Owner included

        await InvitedAsync(shop.Token, "sami@mail.tn");
        var team = await TeamAsync(shop.Token);
        team.Seats.ShouldSatisfyAllConditions(
            s => s.Used.ShouldBe(2), s => s.Max.ShouldBe(TrialPolicy.MaxUsers), s => s.Available.ShouldBe(0));

        var refused = await InviteAsync(shop.Token, "leila@mail.tn");

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(refused)).ShouldNotBeNull().ShouldContain("2 utilisateurs");
    }

    [Test]
    public async Task Two_simultaneous_invitations_cannot_both_take_the_last_seat()
    {
        var shop = await MerchantAsync("fashion");

        var responses = await Task.WhenAll(InviteAsync(shop.Token, "sami@mail.tn"), InviteAsync(shop.Token, "leila@mail.tn"));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).ShouldBe(1);
        (await InvitationRowsAsync(shop.StoreId)).ShouldBe(1);
    }

    [Test]
    public async Task Revoking_frees_the_seat_and_the_link_stops_working()
    {
        var shop = await MerchantAsync("fashion");
        var invitation = await InvitedAsync(shop.Token, "sami@mail.tn");
        var token = LinkTokenFor("sami@mail.tn");

        (await SendAsync(HttpMethod.Delete, $"{Invitations}/{invitation.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await TeamAsync(shop.Token)).ShouldSatisfyAllConditions(
            t => t.Seats.Used.ShouldBe(1), t => t.Invitations.ShouldBeEmpty());
        (await LookupAsync(token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AcceptAsync(token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await InvitedAsync(shop.Token, "leila@mail.tn"); // the freed seat can be used again
    }

    [Test]
    public async Task An_expired_invitation_frees_its_seat_and_the_same_contact_can_be_invited_again()
    {
        var shop = await MerchantAsync("fashion");
        await InvitedAsync(shop.Token, "sami@mail.tn");
        var oldToken = LinkTokenFor("sami@mail.tn");

        Factory.Clock.Now = Factory.Clock.Now.AddDays(7).AddMinutes(1);

        var team = await TeamAsync(shop.Token);
        team.Seats.Used.ShouldBe(1);
        team.Invitations.Single().Status.ShouldBe(InvitationStatus.Expired);
        (await LookupAsync(oldToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AcceptAsync(oldToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await InvitedAsync(shop.Token, "sami@mail.tn");
        (await LookupAsync(LinkTokenFor("sami@mail.tn"))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Accepting_rechecks_the_limit_and_nobody_already_in_the_team_is_removed()
    {
        var shop = await MerchantAsync("fashion");
        await InvitedAsync(shop.Token, "sami@mail.tn");
        // Meanwhile the team became full by another way (e.g. after a downgrade).
        await CreateStaffMemberAsync(shop.StoreId, "vendeur@mail.tn", StoreRole.OrderManager);

        var refused = await AcceptAsync(LinkTokenFor("sami@mail.tn"));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(refused)).ShouldNotBeNull().ShouldContain("limite");
        var team = await TeamAsync(shop.Token);
        team.Members.Count.ShouldBe(2);
        team.Invitations.Single().Status.ShouldBe(InvitationStatus.Pending); // still usable after an upgrade
    }

    // ---------------------------------------------------------------- acceptance

    [Test]
    public async Task A_new_person_accepts_gets_an_account_and_a_session_for_that_shop_with_the_invited_role()
    {
        var shop = await MerchantAsync("fashion");
        await InvitedAsync(shop.Token, "sami@mail.tn", "OrderManager");
        var token = LinkTokenFor("sami@mail.tn");

        var lookup = await LookupAsync(token);
        lookup.StatusCode.ShouldBe(HttpStatusCode.OK, await lookup.Content.ReadAsStringAsync());
        (await ReadAsync<InvitationPreviewDto>(lookup)).ShouldSatisfyAllConditions(
            p => p.StoreName.ShouldBe("Ma Boutique"),
            p => p.Role.ShouldBe(StoreRole.OrderManager),
            p => p.Contact.ShouldBe("s***@mail.tn"),
            p => p.HasAccount.ShouldBeFalse());

        // The person cannot choose a role: an extra "role" field is ignored.
        var accept = await PostAsync("/api/v1/auth/invitations/accept",
            new { token, fullName = "Sami Trabelsi", password = DefaultPassword, role = "Owner", storeId = 999 });

        accept.StatusCode.ShouldBe(HttpStatusCode.OK, await accept.Content.ReadAsStringAsync());
        RefreshSetCookie(accept).ShouldNotBeNull().ShouldContain("httponly", Case.Insensitive);
        var session = await ReadAsync<AuthSessionDto>(accept);
        session.Store.ShouldNotBeNull().ShouldSatisfyAllConditions(
            s => s.Id.ShouldBe(shop.StoreId), s => s.Role.ShouldBe(StoreRole.OrderManager));
        session.User.Email.ShouldBe("sami@mail.tn");

        (await MemberAsync(shop.StoreId, session.User.Id)).ShouldNotBeNull().Status.ShouldBe(MemberStatus.Active);
        (await LoginSessionAsync("sami@mail.tn")).Store!.Id.ShouldBe(shop.StoreId);

        // Single use.
        (await AcceptAsync(token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await TeamAsync(shop.Token)).ShouldSatisfyAllConditions(
            t => t.Invitations.ShouldBeEmpty(), t => t.Seats.Used.ShouldBe(2));
    }

    [Test]
    public async Task A_new_account_needs_a_name_and_a_strong_password()
    {
        var shop = await MerchantAsync("fashion");
        await InvitedAsync(shop.Token, "sami@mail.tn");
        var token = LinkTokenFor("sami@mail.tn");

        (await FieldErrorsAsync(await AcceptAsync(token, fullName: null), "fullName")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(await AcceptAsync(token, password: "faible"), "password")).ShouldNotBeEmpty();
        (await AcceptAsync(token)).StatusCode.ShouldBe(HttpStatusCode.OK); // nothing was used by the failures
    }

    [Test]
    public async Task An_existing_account_must_give_its_password_and_no_second_account_is_created()
    {
        var deco = await MerchantAsync("deco");
        var fashion = await MerchantAsync("fashion");
        var userId = await CreateStaffMemberAsync(deco.StoreId, "sami@mail.tn", StoreRole.ProductManager);

        await InvitedAsync(fashion.Token, "sami@mail.tn", "CustomerService");
        var token = LinkTokenFor("sami@mail.tn");
        (await ReadAsync<InvitationPreviewDto>(await LookupAsync(token))).HasAccount.ShouldBeTrue();

        (await AcceptAsync(token, password: "Mauvais1x")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var accept = await AcceptAsync(token, fullName: null);
        accept.StatusCode.ShouldBe(HttpStatusCode.OK, await accept.Content.ReadAsStringAsync());
        var session = await ReadAsync<AuthSessionDto>(accept);
        session.User.Id.ShouldBe(userId);
        session.Store!.Id.ShouldBe(fashion.StoreId);

        await using var platform = CreateContext(storeId: null);
        (await platform.Users.CountAsync(u => u.NormalizedEmail == "SAMI@MAIL.TN")).ShouldBe(1);
        (await MemberAsync(deco.StoreId, userId)).ShouldNotBeNull().Role.ShouldBe(StoreRole.ProductManager); // untouched
        (await MemberAsync(fashion.StoreId, userId)).ShouldNotBeNull().Role.ShouldBe(StoreRole.CustomerService);
    }

    [Test]
    public async Task Resending_sends_a_new_link_after_a_minute_and_the_old_link_stops_working()
    {
        var shop = await MerchantAsync("fashion");
        var invitation = await InvitedAsync(shop.Token, "sami@mail.tn");
        var first = LinkTokenFor("sami@mail.tn");
        var resend = $"{Invitations}/{invitation.Id}/resend";

        (await SendAsync(HttpMethod.Post, resend, shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // cooldown

        for (var send = 2; send <= StaffInvitationPolicy.MaxSends; send++)
        {
            Factory.Clock.Now = Factory.Clock.Now.AddMinutes(2);
            var response = await SendAsync(HttpMethod.Post, resend, shop.Token);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        Factory.Clock.Now = Factory.Clock.Now.AddMinutes(2);
        (await SendAsync(HttpMethod.Post, resend, shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // 5 sends max

        var latest = LinkTokenFor("sami@mail.tn");
        latest.ShouldNotBe(first);
        (await LookupAsync(first)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await LookupAsync(latest)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_unknown_link_is_refused_and_audited_without_the_token()
    {
        const string forged = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        (await LookupAsync(forged)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await AcceptAsync(forged)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        await using var db = CreateContext(storeId: null);
        var line = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.InvitationAcceptFailed);
        line.StoreId.ShouldBeNull();
        (line.NewValues ?? string.Empty).ShouldNotContain(forged);
    }

    // ---------------------------------------------------------------- who manages whom (D52)

    [Test]
    public async Task An_administrator_manages_only_the_roles_below_administrator()
    {
        var shop = await MerchantAsync("fashion");
        await PayAsync(shop, await BusinessAsync()); // 10 users
        var admin = await StaffTokenAsync(shop.StoreId, StoreRole.Administrator);
        var otherAdminId = await CreateStaffMemberAsync(shop.StoreId, "admin2@mail.tn", StoreRole.Administrator);
        var team = await TeamAsync(admin);
        var ownerId = team.Members.Single(m => m.Role == StoreRole.Owner).UserId;

        (await InviteAsync(admin, "chef@mail.tn", "Administrator")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await InvitedAsync(admin, "vendeur@mail.tn", "ProductManager");

        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{ownerId}/disable", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{otherAdminId}/disable", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/store/members/{otherAdminId}", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        team.Members.Single(m => m.Role == StoreRole.Owner).CanManage.ShouldBeFalse();
        team.Members.Single(m => m.IsCurrentUser).CanManage.ShouldBeFalse();
        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{otherAdminId}/disable", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_owner_is_protected_and_nobody_acts_on_their_own_access()
    {
        var shop = await MerchantAsync("fashion");
        var ownerId = (await TeamAsync(shop.Token)).Members.Single().UserId;

        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{ownerId}/disable", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/store/members/{ownerId}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MemberAsync(shop.StoreId, ownerId)).ShouldNotBeNull().Status.ShouldBe(MemberStatus.Active);
    }

    [TestCase(StoreRole.ProductManager)]
    [TestCase(StoreRole.OrderManager)]
    [TestCase(StoreRole.CustomerService)]
    public async Task Other_roles_cannot_see_or_manage_the_team(StoreRole role)
    {
        var shop = await MerchantAsync("fashion");
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await SendAsync(HttpMethod.Get, Team, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await InviteAsync(token, "sami@mail.tn")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---------------------------------------------------------------- disable / enable / remove

    [Test]
    public async Task Disabling_cuts_access_at_once_frees_the_seat_and_enabling_needs_a_free_seat()
    {
        var shop = await MerchantAsync("fashion");
        var staffToken = await StaffTokenAsync(shop.StoreId, StoreRole.ProductManager);
        var staffId = (await TeamAsync(shop.Token)).Members.Single(m => m.Role == StoreRole.ProductManager).UserId;
        (await SendAsync(HttpMethod.Get, "/api/v1/products", staffToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{staffId}/disable", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Get, "/api/v1/products", staffToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TeamAsync(shop.Token)).Seats.Used.ShouldBe(1);

        // The freed seat is taken by an invitation: re-enabling is then refused (trial: 2 users).
        await InvitedAsync(shop.Token, "sami@mail.tn");
        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{staffId}/enable", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var invitationId = (await TeamAsync(shop.Token)).Invitations.Single().Id;
        (await SendAsync(HttpMethod.Delete, $"{Invitations}/{invitationId}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{staffId}/enable", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Get, "/api/v1/products", staffToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Removing_a_member_keeps_the_account_and_its_other_shops()
    {
        var deco = await MerchantAsync("deco");
        var fashion = await MerchantAsync("fashion");
        var userId = await CreateStaffMemberAsync(deco.StoreId, "sami@mail.tn", StoreRole.ProductManager);
        await InvitedAsync(fashion.Token, "sami@mail.tn");
        (await AcceptAsync(LinkTokenFor("sami@mail.tn"))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await SendAsync(HttpMethod.Delete, $"/api/v1/store/members/{userId}", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await MemberAsync(fashion.StoreId, userId)).ShouldBeNull();
        (await MemberAsync(deco.StoreId, userId)).ShouldNotBeNull().Status.ShouldBe(MemberStatus.Active);
        await using var platform = CreateContext(storeId: null);
        (await platform.Users.AnyAsync(u => u.Id == userId)).ShouldBeTrue();
        (await platform.AuditLogs.AnyAsync(a => a.Action == AuditActions.MemberRemoved && a.StoreId == fashion.StoreId)).ShouldBeTrue();
    }

    [Test]
    public async Task A_shop_cannot_touch_the_invitations_or_members_of_another_shop()
    {
        var deco = await MerchantAsync("deco");
        var fashion = await MerchantAsync("fashion");
        var decoInvitation = await InvitedAsync(deco.Token, "sami@mail.tn");

        // A link of the deco shop always joins the deco shop, whoever opens it.
        var session = await ReadAsync<AuthSessionDto>(await AcceptAsync(LinkTokenFor("sami@mail.tn")));
        session.Store!.Id.ShouldBe(deco.StoreId);
        (await MemberAsync(fashion.StoreId, session.User.Id)).ShouldBeNull();

        (await SendAsync(HttpMethod.Delete, $"{Invitations}/{decoInvitation.Id}", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"{Invitations}/{decoInvitation.Id}/resend", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, $"/api/v1/store/members/{session.User.Id}/disable", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/store/members/{session.User.Id}", fashion.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TeamAsync(fashion.Token)).ShouldSatisfyAllConditions(
            t => t.Invitations.ShouldBeEmpty(), t => t.Members.Count.ShouldBe(1));
        (await MemberAsync(deco.StoreId, session.User.Id)).ShouldNotBeNull().Status.ShouldBe(MemberStatus.Active);
    }

    // ---------------------------------------------------------------- switch shop

    [Test]
    public async Task A_member_of_two_shops_switches_shop_after_a_membership_check()
    {
        var deco = await MerchantAsync("deco");
        var fashion = await MerchantAsync("fashion");
        var outsider = await MerchantAsync("tech");
        await CreateStaffMemberAsync(deco.StoreId, "sami@mail.tn", StoreRole.ProductManager);
        await InvitedAsync(fashion.Token, "sami@mail.tn", "OrderManager");
        (await AcceptAsync(LinkTokenFor("sami@mail.tn"), fullName: null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var login = await LoginAsync("sami@mail.tn");
        var session = await ReadAsync<AuthSessionDto>(login);
        var refresh = RefreshTokenFrom(login);
        var roles = new Dictionary<int, StoreRole> { [deco.StoreId] = StoreRole.ProductManager, [fashion.StoreId] = StoreRole.OrderManager };
        var other = session.Store!.Id == deco.StoreId ? fashion.StoreId : deco.StoreId; // login opens the oldest membership

        // Not a member of "tech": refused, and the current session is untouched.
        (await SwitchAsync(session.AccessToken, refresh, outsider.StoreId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var switched = await SwitchAsync(session.AccessToken, refresh, other);
        switched.StatusCode.ShouldBe(HttpStatusCode.OK, await switched.Content.ReadAsStringAsync());
        (await ReadAsync<AuthSessionDto>(switched)).Store.ShouldNotBeNull().ShouldSatisfyAllConditions(
            s => s.Id.ShouldBe(other), s => s.Role.ShouldBe(roles[other]));

        // The new refresh token stays in the chosen shop.
        var refreshed = await PostWithRefreshCookieAsync("/api/v1/auth/refresh", RefreshTokenFrom(switched));
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<AuthSessionDto>(refreshed)).Store!.Id.ShouldBe(other);
    }
}
