using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>SaaS plans (US-055, D7, D42): prices, limits (null = unlimited), name.</summary>
public class PlanTests
{
    [Test]
    public void A_plan_has_monthly_and_yearly_prices_and_limits()
    {
        var plan = Plan.Create("  Starter ", 110m, 1100m, 100, 2, 1);

        plan.ShouldSatisfyAllConditions(
            p => p.Name.ShouldBe("Starter"),
            p => p.PriceFor(BillingPeriod.Monthly).ShouldBe(110m),
            p => p.PriceFor(BillingPeriod.Yearly).ShouldBe(1100m),
            p => p.MaxProducts.ShouldBe(100),
            p => p.MaxUsers.ShouldBe(2),
            p => p.IsActive.ShouldBeTrue());
    }

    [TestCase(0, 1100)]
    [TestCase(110, 0)]
    [TestCase(-1, 1100)]
    [TestCase(110.0001, 1100)]
    [TestCase(1000001, 1100)]
    public void Prices_must_be_positive_with_three_decimals_at_most(decimal monthly, decimal yearly)
    {
        Should.Throw<DomainException>(() => Plan.Create("Starter", monthly, yearly, 100, 2, 1));
    }

    [TestCase(0, 2)]
    [TestCase(100, 0)]
    [TestCase(-5, 2)]
    [TestCase(1000001, 2)]
    public void Limits_are_at_least_one_or_unlimited(int? products, int? users)
    {
        Should.Throw<DomainException>(() => Plan.Create("Starter", 110m, 1100m, products, users, 1));
    }

    [TestCase("")]
    [TestCase("X")]
    [TestCase("Un nom de plan beaucoup trop long pour être affiché correctement")]
    public void The_name_has_2_to_50_characters(string name)
    {
        Should.Throw<DomainException>(() => Plan.Create(name, 110m, 1100m, 100, 2, 1));
    }

    [Test]
    public void A_plan_can_be_updated_and_deactivated()
    {
        var plan = Plan.Create("Business", 300m, 3000m, 1000, 10, 2);

        plan.Update("Business", 320m, 3200m, null, 20, 2);
        plan.SetActive(false);

        plan.ShouldSatisfyAllConditions(
            p => p.MonthlyPrice.ShouldBe(320m),
            p => p.MaxProducts.ShouldBeNull(),
            p => p.MaxUsers.ShouldBe(20),
            p => p.IsActive.ShouldBeFalse());
    }
}
