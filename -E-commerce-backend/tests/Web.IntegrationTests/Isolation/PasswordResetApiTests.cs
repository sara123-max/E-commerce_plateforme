using System.Net;
using System.Text.RegularExpressions;
using CleanArchitecture.Application.Features.Auth.PasswordReset;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Password recovery (US-005, D17): email link or SMS code, no account enumeration, sessions closed.</summary>
public partial class PasswordResetApiTests : AuthApiTestBase
{
    private const string Email = "amina@mail.tn";
    private const string Phone = "+21698123456";
    private const string NewPassword = "Nouveaumdp2";

    private Task<HttpResponseMessage> ForgotAsync(string identifier) =>
        PostAsync("/api/v1/auth/forgot-password", new { identifier });

    private (string UserId, string Token) LastResetLink()
    {
        var message = Factory.Messages.Messages.Last(m => m.Channel == "email");
        var match = ResetLink().Match(message.Text);
        match.Success.ShouldBeTrue(message.Text);
        return (Uri.UnescapeDataString(match.Groups["uid"].Value), Uri.UnescapeDataString(match.Groups["token"].Value));
    }

    private Task<HttpResponseMessage> ResetWithLinkAsync(string userId, string token, string password = NewPassword) =>
        PostAsync("/api/v1/auth/reset-password", new { userId, token, newPassword = password, confirmPassword = password });

    private Task<HttpResponseMessage> ResetWithCodeAsync(string code, string password = NewPassword, string phone = Phone) =>
        PostAsync("/api/v1/auth/reset-password-with-code", new { phone, code, newPassword = password, confirmPassword = password });

    [Test]
    public async Task An_email_account_receives_a_link_that_changes_the_password_and_closes_sessions()
    {
        var (_, oldRefreshToken) = await RegisterMerchantAsync("fashion", email: Email);
        Factory.Messages.Clear();

        var forgot = await ForgotAsync(Email);
        forgot.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<ForgotPasswordResponse>(forgot)).Channel.ShouldBe(VerificationChannel.Email);

        var (userId, token) = LastResetLink();
        Factory.Messages.Messages.Last().Text.ShouldStartWith("Réinitialisation"); // subject
        Factory.Messages.Messages.Last().Text.ShouldContain("http://app.test/reset-password?uid=");

        var reset = await ResetWithLinkAsync(userId, token);
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        (await LoginAsync(Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LoginAsync(Email, DefaultPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", oldRefreshToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_unknown_email_gets_the_same_answer_and_nothing_is_sent()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        Factory.Messages.Clear();

        var known = await (await ForgotAsync(Email)).Content.ReadAsStringAsync();
        var unknown = await (await ForgotAsync("nobody@mail.tn")).Content.ReadAsStringAsync();

        unknown.ShouldBe(known);
        Factory.Messages.Messages.Count.ShouldBe(1); // only the real account got a message
    }

    [Test]
    public async Task A_reset_link_works_only_once()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        await ForgotAsync(Email);
        var (userId, token) = LastResetLink();

        (await ResetWithLinkAsync(userId, token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var again = await ResetWithLinkAsync(userId, token, "Encoreautre3");
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(again, "token")).ShouldContain(ResetPasswordCommandHandler.InvalidLinkMessage);
    }

    [Test]
    public async Task A_forged_link_is_refused()
    {
        var (session, _) = await RegisterMerchantAsync("fashion", email: Email);

        var response = await ResetWithLinkAsync(session.User.Id, "forged-token");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "token")).ShouldContain(ResetPasswordCommandHandler.InvalidLinkMessage);
    }

    [Test]
    public async Task A_weak_new_password_is_refused_and_the_link_stays_usable()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        await ForgotAsync(Email);
        var (userId, token) = LastResetLink();

        var weak = await ResetWithLinkAsync(userId, token, "abc");
        weak.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(weak, "newPassword")).ShouldNotBeEmpty();

        (await ResetWithLinkAsync(userId, token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Resetting_the_password_unlocks_a_locked_account()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(Email, "Mauvais1motdepasse");
        }

        await ForgotAsync(Email);
        var (userId, token) = LastResetLink();
        (await ResetWithLinkAsync(userId, token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LoginAsync(Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_phone_account_receives_an_sms_code_that_changes_the_password()
    {
        await RegisterMerchantAsync("souk", phone: "98 123 456");
        Factory.Messages.Clear();

        var forgot = await ForgotAsync("98 123 456");
        (await ReadAsync<ForgotPasswordResponse>(forgot)).Channel.ShouldBe(VerificationChannel.Sms);
        var code = Factory.Messages.LastCodeFor(Phone);

        var reset = await ResetWithCodeAsync(code);
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        (await LoginAsync(Phone, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var db = CreateContext(storeId: null);
        var stored = await db.PasswordResetCodes.SingleAsync();
        stored.UsedAt.ShouldNotBeNull();
        stored.CodeHash.ShouldNotContain(code);
    }

    [Test]
    public async Task A_new_sms_code_needs_the_cooldown()
    {
        await RegisterMerchantAsync("souk", phone: Phone);
        Factory.Messages.Clear();

        await ForgotAsync(Phone);
        await ForgotAsync(Phone); // too soon: same answer, no second SMS

        Factory.Messages.Messages.Count.ShouldBe(1);

        Factory.Clock.Now += PasswordResetPolicy.ResendCooldown;
        await ForgotAsync(Phone);
        Factory.Messages.Messages.Count.ShouldBe(2);
    }

    [Test]
    public async Task Five_wrong_sms_codes_block_the_code()
    {
        await RegisterMerchantAsync("souk", phone: Phone);
        await ForgotAsync(Phone);
        var code = Factory.Messages.LastCodeFor(Phone);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < PasswordResetPolicy.MaxCodeAttempts; i++)
        {
            (await ResetWithCodeAsync(wrong)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        var correctButBlocked = await ResetWithCodeAsync(code);
        correctButBlocked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(correctButBlocked, "code")).ShouldContain(ResetPasswordWithCodeCommandHandler.InvalidCodeMessage);
    }

    [Test]
    public async Task An_expired_sms_code_is_refused()
    {
        await RegisterMerchantAsync("souk", phone: Phone);
        await ForgotAsync(Phone);
        var code = Factory.Messages.LastCodeFor(Phone);

        Factory.Clock.Now += PasswordResetPolicy.CodeLifetime;

        (await ResetWithCodeAsync(code)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_unknown_phone_gets_the_same_error_as_a_wrong_code()
    {
        await RegisterMerchantAsync("souk", phone: Phone);
        await ForgotAsync(Phone);

        var unknown = await ResetWithCodeAsync("123456", phone: "+21655000000");

        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(unknown, "code")).ShouldContain(ResetPasswordWithCodeCommandHandler.InvalidCodeMessage);
    }

    [GeneratedRegex(@"uid=(?<uid>[^&\s]+)&token=(?<token>[^\s]+)")]
    private static partial Regex ResetLink();
}
