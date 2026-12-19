using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class PendingRegistrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private static PendingRegistration NewRegistration(string codeHash = "CODE-1") =>
        PendingRegistration.Start(Guid.NewGuid(), "amina@mail.tn", null, "PASSWORD-HASH", codeHash, Now);

    [Test]
    public void The_channel_follows_the_contact()
    {
        NewRegistration().Channel.ShouldBe(VerificationChannel.Email);
        PendingRegistration.Start(Guid.NewGuid(), null, "+21698123456", "H", "C", Now).Channel.ShouldBe(VerificationChannel.Sms);
    }

    [Test]
    public void Exactly_one_contact_is_required()
    {
        Should.Throw<DomainException>(() => PendingRegistration.Start(Guid.NewGuid(), null, null, "H", "C", Now));
        Should.Throw<DomainException>(() => PendingRegistration.Start(Guid.NewGuid(), "a@b.tn", "+21698123456", "H", "C", Now));
    }

    [Test]
    public void The_right_code_verifies_once()
    {
        var registration = NewRegistration();

        registration.VerifyCode("CODE-1", Now.AddMinutes(1)).ShouldBe(CodeCheckResult.Verified);
        registration.VerifiedAt.ShouldBe(Now.AddMinutes(1));
        registration.CodeHash.ShouldBeNull();

        registration.VerifyCode("CODE-1", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.AlreadyUsed);
    }

    [Test]
    public void A_code_expires_after_10_minutes()
    {
        NewRegistration().VerifyCode("CODE-1", Now + RegistrationPolicy.CodeLifetime).ShouldBe(CodeCheckResult.Expired);
    }

    [Test]
    public void Five_wrong_codes_invalidate_the_code()
    {
        var registration = NewRegistration();

        for (var i = 0; i < RegistrationPolicy.MaxCodeAttempts; i++)
        {
            registration.VerifyCode("WRONG", Now).ShouldBe(CodeCheckResult.WrongCode);
        }

        registration.RemainingAttempts.ShouldBe(0);
        registration.VerifyCode("CODE-1", Now).ShouldBe(CodeCheckResult.TooManyAttempts);
    }

    [Test]
    public void A_new_code_needs_the_cooldown_and_replaces_the_old_one()
    {
        var registration = NewRegistration();

        Should.Throw<DomainException>(() => registration.ResendCode("CODE-2", Now.AddSeconds(30)));

        registration.ResendCode("CODE-2", Now + RegistrationPolicy.ResendCooldown);

        registration.VerifyCode("CODE-1", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.WrongCode);
        registration.VerifyCode("CODE-2", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.Verified);
    }

    [Test]
    public void A_new_code_resets_the_attempt_counter()
    {
        var registration = NewRegistration();
        registration.VerifyCode("WRONG", Now);
        registration.VerifyCode("WRONG", Now);

        registration.ResendCode("CODE-2", Now.AddMinutes(1));

        registration.RemainingAttempts.ShouldBe(RegistrationPolicy.MaxCodeAttempts);
    }

    [Test]
    public void The_number_of_codes_sent_is_limited()
    {
        var registration = NewRegistration();
        var time = Now;

        for (var i = 1; i < RegistrationPolicy.MaxCodesSent; i++)
        {
            time += RegistrationPolicy.ResendCooldown;
            registration.ResendCode($"CODE-{i + 1}", time);
        }

        Should.Throw<DomainException>(() => registration.ResendCode("ONE-TOO-MANY", time + RegistrationPolicy.ResendCooldown));
    }

    [Test]
    public void The_step_3_ticket_is_single_use_and_expires()
    {
        var registration = NewRegistration();
        Should.Throw<DomainException>(() => registration.IssueTicket("TICKET", Now));

        registration.VerifyCode("CODE-1", Now);
        registration.IssueTicket("TICKET", Now);

        registration.HasValidTicket("TICKET", Now.AddMinutes(29)).ShouldBeTrue();
        registration.HasValidTicket("OTHER", Now.AddMinutes(1)).ShouldBeFalse();
        registration.HasValidTicket("TICKET", Now + RegistrationPolicy.TicketLifetime).ShouldBeFalse();

        registration.Complete(Now.AddMinutes(2));

        registration.HasValidTicket("TICKET", Now.AddMinutes(3)).ShouldBeFalse();
        registration.PasswordHash.ShouldBeEmpty();
        Should.Throw<DomainException>(() => registration.Complete(Now.AddMinutes(4)));
    }

    [Test]
    public void An_abandoned_sign_up_cannot_be_verified_but_can_be_restarted()
    {
        var registration = NewRegistration();
        var later = Now + RegistrationPolicy.RegistrationLifetime;

        Should.Throw<DomainException>(() => registration.VerifyCode("CODE-1", later));

        registration.Restart("NEW-PASSWORD-HASH", "CODE-9", later);

        registration.VerifyCode("CODE-9", later.AddMinutes(1)).ShouldBe(CodeCheckResult.Verified);
    }
}
