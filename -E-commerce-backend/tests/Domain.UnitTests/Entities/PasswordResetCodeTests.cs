using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class PasswordResetCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public void The_right_code_works_once()
    {
        var code = PasswordResetCode.Create("user-1", "HASH", Now);

        code.Verify("HASH", Now.AddMinutes(1)).ShouldBe(CodeCheckResult.Verified);
        code.Verify("HASH", Now.AddMinutes(2)).ShouldBe(CodeCheckResult.AlreadyUsed);
    }

    [Test]
    public void A_code_expires_after_10_minutes()
    {
        PasswordResetCode.Create("user-1", "HASH", Now)
            .Verify("HASH", Now + PasswordResetPolicy.CodeLifetime).ShouldBe(CodeCheckResult.Expired);
    }

    [Test]
    public void Five_wrong_codes_block_the_code()
    {
        var code = PasswordResetCode.Create("user-1", "HASH", Now);

        for (var i = 0; i < PasswordResetPolicy.MaxCodeAttempts; i++)
        {
            code.Verify("WRONG", Now).ShouldBe(CodeCheckResult.WrongCode);
        }

        code.Verify("HASH", Now).ShouldBe(CodeCheckResult.TooManyAttempts);
    }

    [Test]
    public void A_replaced_code_cannot_be_used_and_new_codes_wait_for_the_cooldown()
    {
        var code = PasswordResetCode.Create("user-1", "HASH", Now);

        code.AllowsNewCode(Now.AddSeconds(30)).ShouldBeFalse();
        code.AllowsNewCode(Now + PasswordResetPolicy.ResendCooldown).ShouldBeTrue();

        code.Invalidate(Now.AddMinutes(1));
        code.Verify("HASH", Now.AddMinutes(1)).ShouldBe(CodeCheckResult.AlreadyUsed);
    }
}
