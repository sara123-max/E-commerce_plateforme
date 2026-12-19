using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class PlanAndRefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Plan_price_depends_on_the_billing_period()
    {
        var plan = Plan.Create("Starter", 110m, 1100m, 100, 2, 1);

        plan.PriceFor(BillingPeriod.Monthly).ShouldBe(110m);
        plan.PriceFor(BillingPeriod.Yearly).ShouldBe(1100m);
    }

    [Test]
    public void Enterprise_plan_has_unlimited_limits()
    {
        var plan = Plan.Create("Enterprise", 400m, 4000m, null, null, 3);

        plan.MaxProducts.ShouldBeNull();
        plan.MaxUsers.ShouldBeNull();
    }

    [Test]
    public void Negative_prices_and_zero_limits_are_rejected()
    {
        Should.Throw<DomainException>(() => Plan.Create("X", -1m, 0m, null, null, 1));
        Should.Throw<DomainException>(() => Plan.Create("X", 1m, 1m, 0, null, 1));
    }

    [Test]
    public void A_refresh_token_is_active_until_it_expires_or_is_revoked()
    {
        var token = new RefreshToken("user-1", "hash-1", storeId: 7, Now, Now.AddDays(7), "127.0.0.1");

        token.IsActive(Now.AddDays(1)).ShouldBeTrue();
        token.IsActive(Now.AddDays(8)).ShouldBeFalse();

        token.Revoke(Now.AddDays(2), "rotated", "hash-2");

        token.IsActive(Now.AddDays(3)).ShouldBeFalse();
        token.ReplacedByTokenHash.ShouldBe("hash-2");
    }
}
