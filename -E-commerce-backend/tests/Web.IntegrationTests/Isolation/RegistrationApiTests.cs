using System.Net;
using CleanArchitecture.Application.Features.Auth.Registration;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Sign-up steps 1–2 through the real HTTP API and PostgreSQL (Phase 2.2).</summary>
public class RegistrationApiTests : AuthApiTestBase
{
    private const string Password = "Motdepasse1";
    private const string Email = "amina@mail.tn";

    private Task<HttpResponseMessage> RegisterWithEmail(string email = Email, string password = Password, string? confirm = null) =>
        PostAsync("/api/v1/auth/register", new { email, password, confirmPassword = confirm ?? password });

    private async Task<RegistrationStartedDto> StartAsync()
    {
        var response = await RegisterWithEmail();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<RegistrationStartedDto>(response);
    }

    private Task<HttpResponseMessage> VerifyAsync(Guid registrationId, string code) =>
        PostAsync("/api/v1/auth/verify", new { registrationId, code });

    [Test]
    public async Task Step_1_sends_a_code_and_stores_only_hashes_and_no_account()
    {
        var response = await RegisterWithEmail(email: "  Amina@Mail.TN ");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var started = await ReadAsync<RegistrationStartedDto>(response);
        started.Channel.ShouldBe(VerificationChannel.Email);
        started.MaskedDestination.ShouldBe("a***@mail.tn");

        var code = Factory.Messages.LastCodeFor(Email);
        code.ShouldMatch("^[0-9]{6}$");

        await using var db = CreateContext(storeId: null);
        var pending = await db.PendingRegistrations.SingleAsync();
        pending.Email.ShouldBe(Email);
        pending.CodeHash.ShouldNotBeNull();
        pending.CodeHash.ShouldNotContain(code);
        pending.PasswordHash.ShouldNotContain(Password);
        (await db.Users.CountAsync()).ShouldBe(0); // D18: no account before step 3
    }

    [Test]
    public async Task Step_1_with_a_phone_sends_an_sms_to_the_normalised_number()
    {
        var response = await PostAsync("/api/v1/auth/register", new { phone = "98 123 456", password = Password, confirmPassword = Password });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await ReadAsync<RegistrationStartedDto>(response)).Channel.ShouldBe(VerificationChannel.Sms);
        Factory.Messages.Messages.Single().ShouldSatisfyAllConditions(
            m => m.Channel.ShouldBe("sms"),
            m => m.To.ShouldBe("+21698123456"));
    }

    [TestCase("not-an-email", null, "email")]
    [TestCase(null, "123", "phone")]
    [TestCase(Email, "98123456", "contact")]
    [TestCase(null, null, "contact")]
    public async Task Invalid_contacts_are_refused(string? email, string? phone, string field)
    {
        var response = await PostAsync("/api/v1/auth/register", new { email, phone, password = Password, confirmPassword = Password });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, field)).ShouldNotBeEmpty();
        Factory.Messages.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task A_weak_password_is_refused_with_french_reasons()
    {
        var response = await RegisterWithEmail(password: "abc");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await FieldErrorsAsync(response, "password");
        errors.ShouldContain(e => e.Contains("au moins 8 caractères"));
        errors.ShouldContain(e => e.Contains("majuscule"));
    }

    [Test]
    public async Task Different_passwords_are_refused()
    {
        var response = await RegisterWithEmail(confirm: "Autremotdepasse1");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "confirmPassword")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task An_email_already_used_by_a_merchant_is_refused()
    {
        await using (var db = CreateContext(storeId: null))
        {
            db.Users.Add(NewUser("existing", Email, Email, UserKind.Staff));
            await db.SaveChangesAsync();
        }

        var response = await RegisterWithEmail();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "email")).ShouldContain("Un compte existe déjà avec cette adresse e-mail.");
    }

    [Test]
    public async Task The_right_code_returns_a_ticket_and_cannot_be_used_twice()
    {
        var started = await StartAsync();
        var code = Factory.Messages.LastCodeFor(Email);

        var response = await VerifyAsync(started.RegistrationId, code);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var verified = await ReadAsync<RegistrationVerifiedDto>(response);
        verified.RegistrationTicket.Length.ShouldBeGreaterThanOrEqualTo(43);

        await using (var db = CreateContext(storeId: null))
        {
            var pending = await db.PendingRegistrations.SingleAsync();
            pending.VerifiedAt.ShouldNotBeNull();
            pending.TicketHash.ShouldNotBe(verified.RegistrationTicket);
        }

        var reuse = await VerifyAsync(started.RegistrationId, code);
        reuse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(reuse, "code")).ShouldContain("Ce code a déjà été utilisé.");
    }

    [Test]
    public async Task Five_wrong_codes_lock_the_code()
    {
        var started = await StartAsync();
        var code = Factory.Messages.LastCodeFor(Email);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var attempt = 1; attempt <= RegistrationPolicy.MaxCodeAttempts; attempt++)
        {
            (await VerifyAsync(started.RegistrationId, wrong)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        var correctButTooLate = await VerifyAsync(started.RegistrationId, code);

        correctButTooLate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(correctButTooLate, "code")).ShouldContain("Trop de tentatives. Demandez un nouveau code.");
    }

    [Test]
    public async Task An_expired_code_is_refused()
    {
        var started = await StartAsync();
        var code = Factory.Messages.LastCodeFor(Email);

        Factory.Clock.Now += RegistrationPolicy.CodeLifetime;

        var response = await VerifyAsync(started.RegistrationId, code);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "code")).ShouldContain("Ce code a expiré. Demandez un nouveau code.");
    }

    [Test]
    public async Task A_new_code_needs_the_cooldown_and_replaces_the_previous_one()
    {
        var started = await StartAsync();
        var firstCode = Factory.Messages.LastCodeFor(Email);

        var tooSoon = await PostAsync("/api/v1/auth/resend-code", new { registrationId = started.RegistrationId });
        tooSoon.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(tooSoon)).ShouldBe("Veuillez patienter avant de demander un nouveau code.");

        Factory.Clock.Now += RegistrationPolicy.ResendCooldown;
        var resent = await PostAsync("/api/v1/auth/resend-code", new { registrationId = started.RegistrationId });
        resent.StatusCode.ShouldBe(HttpStatusCode.OK, await resent.Content.ReadAsStringAsync());
        var secondCode = Factory.Messages.LastCodeFor(Email);

        if (secondCode != firstCode)
        {
            (await VerifyAsync(started.RegistrationId, firstCode)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await VerifyAsync(started.RegistrationId, secondCode)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Starting_again_with_the_same_email_reuses_the_same_sign_up()
    {
        var first = await StartAsync();
        Factory.Clock.Now += RegistrationPolicy.ResendCooldown;

        var second = await ReadAsync<RegistrationStartedDto>(await RegisterWithEmail());

        second.RegistrationId.ShouldBe(first.RegistrationId);
        await using var db = CreateContext(storeId: null);
        (await db.PendingRegistrations.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task An_unknown_sign_up_is_refused()
    {
        var response = await VerifyAsync(Guid.NewGuid(), "123456");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "registrationId")).ShouldNotBeEmpty();
    }
}
