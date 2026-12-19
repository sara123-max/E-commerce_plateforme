using System.Net;
using System.Text.RegularExpressions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Audit logging of authentication and shop creation (brief §11): the events are there, the secrets are not.</summary>
public partial class AuditLogApiTests : AuthApiTestBase
{
    private const string Email = "amina@mail.tn";
    private const string MaskedEmail = "a***@mail.tn";

    private static async Task<List<AuditLog>> LogsAsync(string? action = null)
    {
        await using var db = CreateContext(storeId: null);
        var query = db.AuditLogs.AsQueryable();
        if (action is not null)
        {
            query = query.Where(a => a.Action == action);
        }

        return await query.OrderBy(a => a.Id).ToListAsync();
    }

    private static async Task<string> UserIdAsync(string email)
    {
        await using var db = CreateContext(storeId: null);
        return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    [Test]
    public async Task Sign_up_records_registration_verification_account_shop_and_owner_membership()
    {
        var (session, _) = await RegisterMerchantAsync("fashion", email: Email);
        var storeId = session.Store!.Id;
        var userId = session.User.Id;

        var logs = await LogsAsync();

        // The last three are saved together, in one transaction: their order is not guaranteed.
        logs.Select(l => l.Action).ShouldBe(
            new[]
            {
                AuditActions.RegistrationStarted,
                AuditActions.RegistrationVerified,
                AuditActions.AccountCreated,
                AuditActions.StoreCreated,
                AuditActions.MemberAdded,
            },
            ignoreOrder: true);
        logs[0].Action.ShouldBe(AuditActions.RegistrationStarted);

        logs[0].UserName.ShouldBe(MaskedEmail);
        logs[0].StoreId.ShouldBeNull();
        logs.Skip(2).ShouldAllBe(l => l.StoreId == storeId && l.UserId == userId);
        logs.Single(l => l.Action == AuditActions.StoreCreated).NewValues.ShouldNotBeNull().ShouldContain("fashion");
        logs.Single(l => l.Action == AuditActions.MemberAdded).NewValues.ShouldNotBeNull().ShouldContain("Owner");
    }

    [Test]
    public async Task A_wrong_verification_code_is_recorded_without_the_code()
    {
        var start = await PostAsync("/api/v1/auth/register", new { email = Email, password = DefaultPassword, confirmPassword = DefaultPassword });
        var registrationId = (await ReadAsync<CleanArchitecture.Application.Features.Auth.Registration.RegistrationStartedDto>(start)).RegistrationId;
        var code = Factory.Messages.LastCodeFor(Email);
        var wrong = code == "000000" ? "111111" : "000000";

        (await PostAsync("/api/v1/auth/verify", new { registrationId, code = wrong })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var failure = (await LogsAsync(AuditActions.RegistrationVerificationFailed)).Single();
        failure.NewValues.ShouldNotBeNull().ShouldContain("WrongCode");
        failure.NewValues.ShouldNotContain(wrong);
    }

    [Test]
    public async Task A_successful_login_is_recorded_in_the_shop()
    {
        var (session, _) = await RegisterMerchantAsync("fashion", email: Email);

        (await LoginAsync(Email)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var login = (await LogsAsync(AuditActions.LoginSucceeded)).Single();
        login.ShouldSatisfyAllConditions(
            l => l.UserId.ShouldBe(session.User.Id),
            l => l.StoreId.ShouldBe(session.Store!.Id),
            l => l.UserName.ShouldBe(Email));
    }

    [Test]
    public async Task Failed_logins_are_recorded_with_a_reason_and_a_masked_identifier()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        var userId = await UserIdAsync(Email);

        await LoginAsync(Email, "Mauvais1motdepasse");
        await LoginAsync("nobody@mail.tn", "Mauvais1motdepasse");

        var failures = await LogsAsync(AuditActions.LoginFailed);
        failures.Count.ShouldBe(2);

        failures[0].ShouldSatisfyAllConditions(
            l => l.UserId.ShouldBe(userId),
            l => l.UserName.ShouldBe(MaskedEmail),
            l => l.StoreId.ShouldBeNull(),
            l => l.NewValues.ShouldNotBeNull().ShouldContain("wrong-password"));

        failures[1].ShouldSatisfyAllConditions(
            l => l.UserId.ShouldBeNull(),
            l => l.UserName.ShouldBe("n***@mail.tn"),
            l => l.NewValues.ShouldNotBeNull().ShouldContain("unknown-account"));
    }

    [Test]
    public async Task The_attempt_that_locks_the_account_is_recorded_once()
    {
        await RegisterMerchantAsync("fashion", email: Email);

        for (var i = 0; i < 6; i++)
        {
            await LoginAsync(Email, "Mauvais1motdepasse");
        }

        (await LogsAsync(AuditActions.AccountLocked)).Count.ShouldBe(1);
        (await LogsAsync(AuditActions.LoginFailed)).Last().NewValues.ShouldNotBeNull().ShouldContain("locked-out");
    }

    [Test]
    public async Task Password_reset_requests_and_completion_are_recorded()
    {
        await RegisterMerchantAsync("fashion", email: Email);
        var userId = await UserIdAsync(Email);

        await PostAsync("/api/v1/auth/forgot-password", new { identifier = Email });
        await PostAsync("/api/v1/auth/forgot-password", new { identifier = "nobody@mail.tn" });

        var requests = await LogsAsync(AuditActions.PasswordResetRequested);
        requests.Count.ShouldBe(2);
        requests[0].UserId.ShouldBe(userId);
        requests[1].UserId.ShouldBeNull();
        requests[1].NewValues.ShouldNotBeNull().Replace(" ", "").ShouldContain("\"accountFound\":false"); // jsonb adds spaces

        var (uid, token) = LastResetLink();
        (await PostAsync("/api/v1/auth/reset-password",
            new { userId = uid, token = "forged", newPassword = "Nouveaumdp2", confirmPassword = "Nouveaumdp2" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PostAsync("/api/v1/auth/reset-password",
            new { userId = uid, token, newPassword = "Nouveaumdp2", confirmPassword = "Nouveaumdp2" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LogsAsync(AuditActions.PasswordResetFailed)).Single().UserId.ShouldBe(userId);
        (await LogsAsync(AuditActions.PasswordResetCompleted)).Single().UserId.ShouldBe(userId);
    }

    [Test]
    public async Task A_reused_refresh_token_is_recorded_as_a_security_event()
    {
        var (session, refreshToken) = await RegisterMerchantAsync("fashion", email: Email);

        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", refreshToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostWithRefreshCookieAsync("/api/v1/auth/refresh", refreshToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await LogsAsync(AuditActions.RefreshTokenReused)).Single().UserId.ShouldBe(session.User.Id);
    }

    [Test]
    public async Task No_password_code_or_token_is_ever_written_to_the_audit_log()
    {
        var (session, refreshToken) = await RegisterMerchantAsync("fashion", email: Email);
        await LoginAsync(Email, "Mauvais1motdepasse");
        await LoginAsync(Email);
        await PostAsync("/api/v1/auth/forgot-password", new { identifier = Email });
        var (uid, resetToken) = LastResetLink();
        await PostAsync("/api/v1/auth/reset-password",
            new { userId = uid, token = resetToken, newPassword = "Nouveaumdp2", confirmPassword = "Nouveaumdp2" });

        var codes = Factory.Messages.Messages
            .SelectMany(m => SixDigits().Matches(m.Text).Select(x => x.Value))
            .ToList();
        codes.ShouldNotBeEmpty();
        string[] secrets = [DefaultPassword, "Mauvais1motdepasse", "Nouveaumdp2", refreshToken, session.AccessToken, resetToken, .. codes];

        foreach (var log in await LogsAsync())
        {
            var text = string.Join("|", log.Action, log.UserName, log.EntityType, log.EntityId, log.OldValues, log.NewValues);
            foreach (var secret in secrets)
            {
                text.ShouldNotContain(secret, Case.Sensitive, $"{log.Action} contains a secret");
            }
        }
    }

    private (string UserId, string Token) LastResetLink()
    {
        var message = Factory.Messages.Messages.Last(m => m.Channel == "email");
        var match = ResetLink().Match(message.Text);
        match.Success.ShouldBeTrue(message.Text);
        return (Uri.UnescapeDataString(match.Groups["uid"].Value), Uri.UnescapeDataString(match.Groups["token"].Value));
    }

    [GeneratedRegex(@"uid=(?<uid>[^&\s]+)&token=(?<token>[^\s]+)")]
    private static partial Regex ResetLink();

    [GeneratedRegex(@"\b[0-9]{6}\b")]
    private static partial Regex SixDigits();
}
