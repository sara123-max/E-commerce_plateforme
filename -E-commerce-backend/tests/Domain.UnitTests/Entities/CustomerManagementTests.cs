using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

/// <summary>What the shop can change on a customer (D33): the name, the blocking (with a reason), internal notes.</summary>
public class CustomerManagementTests
{
    private static Customer Amina() => Customer.Create("user-1", "Amina", "amina@mail.tn", "98123456");

    [Test]
    public void Renaming_changes_only_the_name()
    {
        var customer = Amina();

        customer.Rename("  Amina Ben Ali ");

        customer.FullName.ShouldBe("Amina Ben Ali");
        customer.Email.ShouldBe("amina@mail.tn");
        customer.Phone.ShouldBe("98123456");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void A_customer_cannot_be_renamed_to_nothing(string name)
    {
        Should.Throw<DomainException>(() => Amina().Rename(name));
    }

    [Test]
    public void A_name_longer_than_the_limit_is_refused()
    {
        Should.Throw<DomainException>(() => Amina().Rename(new string('a', Customer.FullNameMaxLength + 1)));
    }

    [TestCase("")]
    [TestCase("  ")]
    public void Blocking_needs_a_reason(string reason)
    {
        var customer = Amina();

        Should.Throw<DomainException>(() => customer.Block(reason)).Message.ShouldContain("raison");
        customer.IsBlocked.ShouldBeFalse();
    }

    [Test]
    public void A_customer_is_blocked_and_unblocked_only_once()
    {
        var customer = Amina();

        customer.Block(" Colis refusés trois fois ");
        customer.BlockedReason.ShouldBe("Colis refusés trois fois");
        Should.Throw<DomainException>(() => customer.Block("encore"));

        customer.Unblock();
        customer.IsBlocked.ShouldBeFalse();
        customer.BlockedReason.ShouldBeNull();
        Should.Throw<DomainException>(() => customer.Unblock());
    }

    [Test]
    public void A_note_is_trimmed_dated_and_signed()
    {
        var now = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

        var note = Amina().AddNote("staff-1", "", "  Préfère être appelée le soir  ", now);

        note.ShouldSatisfyAllConditions(
            n => n.Text.ShouldBe("Préfère être appelée le soir"),
            n => n.AuthorUserId.ShouldBe("staff-1"),
            n => n.AuthorName.ShouldBe("Équipe"),
            n => n.CreatedAt.ShouldBe(now));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_note_is_refused(string text)
    {
        Should.Throw<DomainException>(() => Amina().AddNote("staff-1", "Leïla", text, DateTimeOffset.UtcNow));
    }

    [Test]
    public void A_note_longer_than_the_limit_is_refused()
    {
        Should.Throw<DomainException>(() =>
            Amina().AddNote("staff-1", "Leïla", new string('a', CustomerNote.TextMaxLength + 1), DateTimeOffset.UtcNow));
    }
}
