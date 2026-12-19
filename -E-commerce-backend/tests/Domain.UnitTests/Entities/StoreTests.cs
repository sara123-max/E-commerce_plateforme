using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class StoreTests
{
    [TestCase("fashion", "fashion")]
    [TestCase("  Ma-Boutique2 ", "ma-boutique2")]
    [TestCase("abc", "abc")]
    public void Valid_subdomains_are_normalised(string input, string expected)
    {
        Store.Create("Ma boutique", input).Subdomain.ShouldBe(expected);
    }

    [TestCase("ab")]
    [TestCase("-shop")]
    [TestCase("shop-")]
    [TestCase("my_shop")]
    [TestCase("my.shop")]
    [TestCase("boutique é")]
    [TestCase("")]
    public void Invalid_subdomains_are_rejected(string input)
    {
        Should.Throw<DomainException>(() => Store.Create("Ma boutique", input));
    }

    [TestCase("www")]
    [TestCase("ADMIN")]
    [TestCase("api")]
    public void Reserved_subdomains_are_rejected(string input)
    {
        Should.Throw<DomainException>(() => Store.Create("Ma boutique", input));
    }

    [Test]
    public void A_store_requires_a_name()
    {
        Should.Throw<DomainException>(() => Store.Create("  ", "fashion"));
    }

    [Test]
    public void New_store_defaults_to_Tunisian_settings()
    {
        var store = Store.Create("Fashion", "fashion");

        store.Currency.ShouldBe("TND");
        store.Language.ShouldBe("fr");
        store.TimeZone.ShouldBe("Africa/Tunis");
        store.Status.ShouldBe(StoreStatus.Active);
    }

    [Test]
    public void A_suspension_records_who_when_and_why_and_reactivation_clears_it()
    {
        var store = Store.Create("Ma boutique", "fashion");
        var now = new DateTimeOffset(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);

        store.Suspend("  Impayé  ", "admin-1", now);

        store.ShouldSatisfyAllConditions(
            s => s.Status.ShouldBe(StoreStatus.Suspended),
            s => s.SuspendedAt.ShouldBe(now),
            s => s.SuspendedByUserId.ShouldBe("admin-1"),
            s => s.SuspensionReason.ShouldBe("Impayé"));
        Should.Throw<DomainException>(() => store.Suspend("encore", "admin-1", now)); // already suspended

        store.Reactivate();

        store.ShouldSatisfyAllConditions(
            s => s.Status.ShouldBe(StoreStatus.Active),
            s => s.SuspendedAt.ShouldBeNull(),
            s => s.SuspensionReason.ShouldBeNull());
        Should.Throw<DomainException>(() => store.Reactivate()); // not suspended
    }

    [TestCase("")]
    [TestCase("   ")]
    public void A_suspension_needs_a_reason(string reason)
    {
        Should.Throw<DomainException>(() => Store.Create("Ma boutique", "fashion").Suspend(reason, "admin-1", DateTimeOffset.UtcNow));
    }
}
