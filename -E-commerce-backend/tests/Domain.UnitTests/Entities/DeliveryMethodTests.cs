using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class DeliveryMethodTests
{
    private static DeliveryMethodDetails Details(
        string[]? governorates = null,
        decimal fee = 8m,
        decimal? freeFrom = null,
        int? minDays = 2,
        int? maxDays = 4,
        string carrier = "Mon propre service de livraison") =>
        new("Livraison à domicile", null, DeliveryType.HomeDelivery, carrier, fee, freeFrom,
            governorates ?? ["Tunis", "Ariana"], minDays, maxDays, IsActive: true, SortOrder: 0);

    [Test]
    public void Governorates_are_kept_once_with_their_official_spelling_and_order()
    {
        var method = DeliveryMethod.Create(Details(["sfax", "Ariana", "SFAX", " tunis "]));

        method.Governorates.ShouldBe(new[] { "Ariana", "Sfax", "Tunis" });
        method.Serves("Sfax").ShouldBeTrue();
        method.Serves("sousse").ShouldBeFalse();
    }

    [Test]
    public void A_method_delivers_to_at_least_one_real_governorate()
    {
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details([])));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(["Paris"])));
    }

    [TestCase(99.999, 8)]
    [TestCase(100, 0)]
    [TestCase(250, 0)]
    public void Delivery_is_free_from_the_threshold(decimal subtotal, decimal expectedFee)
    {
        DeliveryMethod.Create(Details(freeFrom: 100m)).FeeFor(subtotal).ShouldBe(expectedFee);
    }

    [Test]
    public void Without_threshold_the_fee_always_applies()
    {
        DeliveryMethod.Create(Details()).FeeFor(10_000m).ShouldBe(8m);
    }

    [TestCase(2, 4, "2 à 4 jours")]
    [TestCase(1, 1, "1 jour")]
    [TestCase(3, 3, "3 jours")]
    [TestCase(0, 1, "0 à 1 jour")]
    [TestCase(0, 0, "Le jour même")]
    [TestCase(null, null, null)]
    public void The_delay_is_written_for_the_customer(int? min, int? max, string? expected)
    {
        DeliveryMethod.Create(Details(minDays: min, maxDays: max)).EstimatedDelay.ShouldBe(expected);
    }

    [Test]
    public void Wrong_delays_amounts_and_carrier_are_refused()
    {
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(minDays: 5, maxDays: 2)));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(minDays: 2, maxDays: null)));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(minDays: 0, maxDays: 61)));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(fee: -1m)));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(freeFrom: 0m)));
        Should.Throw<DomainException>(() => DeliveryMethod.Create(Details(carrier: " ")));
    }
}
