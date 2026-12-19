using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class CustomerTests
{
    [Test]
    public void Email_is_normalised_to_lower_case()
    {
        var customer = Customer.Create("user-1", "  Amina Ben Ali ", " Amina@Mail.TN ", null);

        customer.FullName.ShouldBe("Amina Ben Ali");
        customer.Email.ShouldBe("amina@mail.tn");
        customer.Phone.ShouldBeNull();
    }

    [Test]
    public void A_customer_can_sign_up_with_a_phone_only()
    {
        var customer = Customer.Create("user-1", "Amina", null, " +21698123456 ");

        customer.Email.ShouldBeNull();
        customer.Phone.ShouldBe("+21698123456");
    }

    [Test]
    public void Email_or_phone_is_required()
    {
        Should.Throw<DomainException>(() => Customer.Create("user-1", "Amina", " ", null));
    }

    [Test]
    public void Full_name_is_required()
    {
        Should.Throw<DomainException>(() => Customer.Create("user-1", " ", "a@b.tn", null));
    }

    [Test]
    public void Blocking_keeps_the_reason_and_unblocking_clears_it()
    {
        var customer = Customer.Create("user-1", "Amina", "a@b.tn", null);

        customer.Block("Commandes non récupérées");
        customer.IsBlocked.ShouldBeTrue();
        customer.BlockedReason.ShouldBe("Commandes non récupérées");

        customer.Unblock();
        customer.IsBlocked.ShouldBeFalse();
        customer.BlockedReason.ShouldBeNull();
    }

    [Test]
    public void An_address_is_trimmed()
    {
        var address = CustomerAddress.Create(" Amina ", " 98123456 ", " 12 rue de Marseille ", " Tunis ", " Tunis ", " 1001 ", " Maison ");

        address.FullName.ShouldBe("Amina");
        address.Street.ShouldBe("12 rue de Marseille");
        address.PostalCode.ShouldBe("1001");
        address.Label.ShouldBe("Maison");
        address.IsDefault.ShouldBeFalse();
    }

    [TestCase("", "98123456", "12 rue", "Tunis", "Tunis")]
    [TestCase("Amina", "", "12 rue", "Tunis", "Tunis")]
    [TestCase("Amina", "98123456", " ", "Tunis", "Tunis")]
    [TestCase("Amina", "98123456", "12 rue", "", "Tunis")]
    [TestCase("Amina", "98123456", "12 rue", "Tunis", "")]
    public void An_address_requires_its_delivery_fields(string name, string phone, string street, string city, string governorate)
    {
        Should.Throw<DomainException>(() => CustomerAddress.Create(name, phone, street, city, governorate));
    }
}
