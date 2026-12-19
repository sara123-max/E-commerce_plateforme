using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class CategoryTreeTests
{
    // 1 Vêtements > 2 Homme > 3 Chemises ; 4 Chaussures
    private static readonly Dictionary<int, int?> Tree = new() { [1] = null, [2] = 1, [3] = 2, [4] = null };

    [Test]
    public void A_category_can_move_under_an_unrelated_category() =>
        Should.NotThrow(() => CategoryTree.EnsureValidParent(4, 2, Tree));

    [Test]
    public void A_category_cannot_be_its_own_parent() =>
        Should.Throw<DomainException>(() => CategoryTree.EnsureValidParent(2, 2, Tree));

    [Test]
    public void A_category_cannot_move_under_its_descendant() =>
        Should.Throw<DomainException>(() => CategoryTree.EnsureValidParent(1, 3, Tree));

    [Test]
    public void The_height_of_a_subtree_counts_its_levels()
    {
        CategoryTree.HeightOf(1, Tree).ShouldBe(3);
        CategoryTree.HeightOf(4, Tree).ShouldBe(1);
    }

    [Test]
    public void Moving_a_subtree_cannot_exceed_the_maximum_depth()
    {
        // A chain of 5 levels: 10 > 11 > 12 > 13 > 14, plus the 3-level subtree 1 > 2 > 3.
        var tree = new Dictionary<int, int?>(Tree) { [10] = null, [11] = 10, [12] = 11, [13] = 12, [14] = 13 };

        Should.Throw<DomainException>(() => CategoryTree.EnsureValidParent(1, 12, tree)); // 3 + 3 = 6 levels
        Should.NotThrow(() => CategoryTree.EnsureValidParent(4, 13, tree)); // 4 + 1 = 5 levels
        Should.Throw<DomainException>(() => CategoryTree.EnsureValidParent(null, 14, tree)); // new 6th level
    }

    [Test]
    public void A_category_needs_a_name() =>
        Should.Throw<DomainException>(() => Category.Create("  ", null));
}

public class ProductTests
{
    [Test]
    public void The_sku_is_trimmed_and_upper_cased() =>
        Product.Create("Chemise", "  ch-001_a ", 10m).Sku.ShouldBe("CH-001_A");

    [TestCase("")]
    [TestCase("CH 001")]
    [TestCase("-CH")]
    [TestCase("CH/001")]
    public void An_invalid_sku_is_refused(string sku) =>
        Should.Throw<DomainException>(() => Product.Create("Chemise", sku, 10m));

    [Test]
    public void The_promo_price_cannot_exceed_the_price()
    {
        var product = Product.Create("Chemise", "CH-1", 50m);

        Should.Throw<DomainException>(() => product.SetPricing(50m, 60m, null));
        Should.NotThrow(() => product.SetPricing(50m, 50m, null));
        Should.NotThrow(() => product.SetPricing(50m, 39.900m, 20m));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void The_price_must_be_positive(decimal price) =>
        Should.Throw<DomainException>(() => Product.Create("Chemise", "CH-1", price));

    [Test]
    public void The_cost_price_cannot_be_negative() =>
        Should.Throw<DomainException>(() => Product.Create("Chemise", "CH-1", 50m).SetPricing(50m, null, -1m));

    [Test]
    public void The_initial_stock_is_recorded_as_a_movement()
    {
        var product = Product.Create("Chemise", "CH-1", 50m);

        var movement = product.SetInitialStock(12);

        product.StockQuantity.ShouldBe(12);
        movement.ShouldNotBeNull();
        movement.Type.ShouldBe(StockMovementType.In);
        movement.Quantity.ShouldBe(12);
        movement.StockAfter.ShouldBe(12);
        product.SetInitialStock(0).ShouldBeNull();
        Should.Throw<DomainException>(() => Product.Create("Chemise", "CH-2", 50m).SetInitialStock(-1));
    }

    [TestCase(0, 5, StockLevel.OutOfStock)]
    [TestCase(5, 5, StockLevel.Low)]
    [TestCase(6, 5, StockLevel.InStock)]
    [TestCase(1, 0, StockLevel.InStock)]
    public void The_stock_level_uses_the_alert_threshold(int quantity, int threshold, StockLevel expected) =>
        Product.LevelFor(quantity, threshold).ShouldBe(expected);
}

public class ProductVariantTests
{
    private static readonly Product Shirt = Product.Create("Chemise", "CH-1", 50m);

    [Test]
    public void A_variant_needs_at_least_one_option() =>
        Should.Throw<DomainException>(() => ProductVariant.Create(Shirt, " ", null, null, "CH-1-X", null));

    [Test]
    public void The_label_lists_the_options_in_order() =>
        ProductVariant.Create(Shirt, "M", "Rouge", null, "CH-1-M-R", null).Label.ShouldBe("M / Rouge");

    [Test]
    public void Options_are_compared_without_case_or_spaces() =>
        ProductVariant.Create(Shirt, "M", "Rouge", null, "CH-1-M-R", null).HasSameOptionsAs(" m", "ROUGE", null).ShouldBeTrue();

    [Test]
    public void A_variant_price_must_be_positive() =>
        Should.Throw<DomainException>(() => ProductVariant.Create(Shirt, "M", null, null, "CH-1-M", 0m));
}

public class StockMovementTests
{
    [Test]
    public void An_entry_is_positive_and_an_exit_negative()
    {
        Should.Throw<DomainException>(() => StockMovement.Record(1, null, StockMovementType.In, -2, 3, null, null));
        Should.Throw<DomainException>(() => StockMovement.Record(1, null, StockMovementType.Out, 2, 3, null, null));
        Should.NotThrow(() => StockMovement.Record(1, null, StockMovementType.Out, -2, 3, "Casse", null));
    }

    [Test]
    public void A_movement_cannot_be_zero_nor_leave_a_negative_stock()
    {
        Should.Throw<DomainException>(() => StockMovement.Record(1, null, StockMovementType.Adjustment, 0, 3, null, null));
        Should.Throw<DomainException>(() => StockMovement.Record(1, null, StockMovementType.Out, -5, -1, null, null));
    }
}
