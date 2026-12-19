using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>Coupon rules (US-038/039, D34): codes, amounts, validity days, number of uses.</summary>
public class CouponTests
{
    private static readonly DateOnly Today = new(2026, 12, 19);

    private static Coupon Make(
        CouponType type = CouponType.Percentage, decimal value = 10m, DateOnly? startsOn = null, DateOnly? endsOn = null,
        int? maxUses = null, bool isActive = true, string code = "ete2026") =>
        Coupon.Create(new CouponDetails(code, type, value, startsOn, endsOn, maxUses, isActive));

    [Test]
    public void The_code_is_stored_in_capitals_without_spaces()
    {
        Make(code: " ete 2026 ").Code.ShouldBe("ETE2026");
        Coupon.NormalizeCode("bien-venue_1").ShouldBe("BIEN-VENUE_1");
    }

    [TestCase("ab")]
    [TestCase("été2026")]
    [TestCase("promo!")]
    public void A_bad_code_is_refused(string code)
    {
        Should.Throw<DomainException>(() => Make(code: code));
    }

    [TestCase(100.0, 15.0, 15.0)]
    [TestCase(89.9, 10.0, 8.99)]
    [TestCase(33.333, 33.33, 11.11)] // rounded to the millime
    [TestCase(50.0, 100.0, 50.0)]
    public void A_percentage_is_taken_from_the_subtotal(decimal subtotal, decimal percent, decimal expected)
    {
        Make(CouponType.Percentage, percent).DiscountFor(subtotal).ShouldBe(expected);
    }

    [Test]
    public void A_fixed_amount_never_goes_beyond_the_subtotal()
    {
        var coupon = Make(CouponType.FixedAmount, 20m);

        coupon.DiscountFor(100m).ShouldBe(20m);
        coupon.DiscountFor(15m).ShouldBe(15m);
        coupon.DiscountFor(0m).ShouldBe(0m);
    }

    [TestCase(CouponType.Percentage, 0)]
    [TestCase(CouponType.Percentage, 101)]
    [TestCase(CouponType.Percentage, 10.555)]
    [TestCase(CouponType.FixedAmount, 0)]
    [TestCase(CouponType.FixedAmount, 1.2345)]
    public void A_bad_value_is_refused(CouponType type, decimal value)
    {
        Should.Throw<DomainException>(() => Make(type, value));
    }

    [Test]
    public void It_can_be_used_only_between_its_days_both_included()
    {
        var coupon = Make(startsOn: Today, endsOn: Today.AddDays(2));

        coupon.WhyNotUsable(Today.AddDays(-1)).ShouldNotBeNull().ShouldContain("à partir du 19/12/2026");
        coupon.WhyNotUsable(Today).ShouldBeNull();
        coupon.WhyNotUsable(Today.AddDays(2)).ShouldBeNull();
        coupon.WhyNotUsable(Today.AddDays(3)).ShouldBe("Ce code promo a expiré.");
    }

    [Test]
    public void The_end_cannot_be_before_the_start()
    {
        Should.Throw<DomainException>(() => Make(startsOn: Today, endsOn: Today.AddDays(-1)));
    }

    [Test]
    public void It_stops_after_its_last_use()
    {
        var coupon = Make(maxUses: 2);

        coupon.RecordUse(Today);
        coupon.RecordUse(Today);

        coupon.UsedCount.ShouldBe(2);
        coupon.WhyNotUsable(Today).ShouldNotBeNull().ShouldContain("nombre maximal");
        Should.Throw<DomainException>(() => coupon.RecordUse(Today));
    }

    [Test]
    public void A_switched_off_coupon_cannot_be_used()
    {
        Make(isActive: false).WhyNotUsable(Today).ShouldBe("Ce code promo n'est plus valable.");
    }

    [Test]
    public void The_maximum_cannot_go_below_the_uses_already_made()
    {
        var coupon = Make(maxUses: 5);
        coupon.RecordUse(Today);
        coupon.RecordUse(Today);

        Should.Throw<DomainException>(() =>
            coupon.Update(new CouponDetails("ETE2026", CouponType.Percentage, 10m, null, null, 1, true)));
        coupon.Update(new CouponDetails("ETE2026", CouponType.Percentage, 10m, null, null, 2, true));
        coupon.MaxUses.ShouldBe(2);
    }
}
