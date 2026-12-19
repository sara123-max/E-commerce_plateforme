using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.UnitTests.Common;

public class ValueObjectTests
{
    private sealed class Money : ValueObject
    {
        public Money(decimal amount, string currency)
        {
            Amount = amount;
            Currency = currency;
        }

        public decimal Amount { get; }

        public string Currency { get; }

        protected override IEnumerable<object> GetEqualityComponents()
        {
            yield return Amount;
            yield return Currency;
        }
    }

    [Test]
    public void Values_with_the_same_components_are_equal()
    {
        var first = new Money(110m, "TND");
        var second = new Money(110m, "TND");

        first.Equals(second).ShouldBeTrue();
        (first == second).ShouldBeTrue();
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Test]
    public void Values_with_a_different_component_are_not_equal()
    {
        var dinars = new Money(110m, "TND");
        var euros = new Money(110m, "EUR");

        dinars.Equals(euros).ShouldBeFalse();
        (dinars != euros).ShouldBeTrue();
    }

    [Test]
    public void A_value_is_never_equal_to_null()
    {
        new Money(110m, "TND").Equals(null).ShouldBeFalse();
    }
}
