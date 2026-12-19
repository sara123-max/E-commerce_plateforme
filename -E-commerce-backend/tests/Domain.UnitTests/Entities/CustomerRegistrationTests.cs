using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class CustomerRegistrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private static CustomerRegistration Start(string? email = "client@mail.tn", string? phone = null) =>
        CustomerRegistration.Start(Guid.NewGuid(), "  Sami Trabelsi ", email, phone, "password-hash", "code-hash", Now);

    [Test]
    public void A_sign_up_with_an_email_sends_the_code_by_email()
    {
        var registration = Start();

        registration.Channel.ShouldBe(VerificationChannel.Email);
        registration.Destination.ShouldBe("client@mail.tn");
        registration.FullName.ShouldBe("Sami Trabelsi");
        registration.CodeExpiresAt.ShouldBe(Now.AddMinutes(10));
    }

    [Test]
    public void Email_or_phone_and_a_name_are_required()
    {
        Should.Throw<DomainException>(() => Start(email: null, phone: null));
        Should.Throw<DomainException>(() => Start(email: "client@mail.tn", phone: "+21698123456"));
        Should.Throw<DomainException>(() =>
            CustomerRegistration.Start(Guid.NewGuid(), " ", "client@mail.tn", null, "password-hash", "code-hash", Now));
    }

    [Test]
    public void The_right_code_is_accepted_once()
    {
        var registration = Start();

        registration.VerifyCode("code-hash", Now.AddMinutes(1)).ShouldBe(CodeCheckResult.Verified);
        registration.VerifyCode("code-hash", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.TooManyAttempts); // the code is gone
    }

    [Test]
    public void Five_wrong_codes_invalidate_the_code()
    {
        var registration = Start();

        for (var i = 0; i < 5; i++)
        {
            registration.VerifyCode("wrong", Now).ShouldBe(CodeCheckResult.WrongCode);
        }

        registration.RemainingAttempts.ShouldBe(0);
        registration.VerifyCode("code-hash", Now).ShouldBe(CodeCheckResult.TooManyAttempts);
    }

    [Test]
    public void An_expired_code_is_refused()
    {
        Start().VerifyCode("code-hash", Now.AddMinutes(11)).ShouldBe(CodeCheckResult.Expired);
    }

    [Test]
    public void A_new_code_waits_for_the_cooldown()
    {
        var registration = Start();

        Should.Throw<DomainException>(() => registration.ResendCode("new-hash", Now.AddSeconds(30)));
        registration.ResendCode("new-hash", Now.AddSeconds(61));
        registration.VerifyCode("new-hash", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.Verified);
    }

    [Test]
    public void Completing_the_sign_up_keeps_no_secret()
    {
        var registration = Start();
        registration.VerifyCode("code-hash", Now);

        registration.Complete(Now);

        registration.CompletedAt.ShouldBe(Now);
        registration.PasswordHash.ShouldBeEmpty();
        registration.CodeHash.ShouldBeNull();
        Should.Throw<DomainException>(() => registration.Complete(Now));
    }
}
