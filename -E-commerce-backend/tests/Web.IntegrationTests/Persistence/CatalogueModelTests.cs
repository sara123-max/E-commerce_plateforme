using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CleanArchitecture.Web.IntegrationTests.Persistence;

/// <summary>Persistence rules of the catalogue (Phase 3), checked on the EF Core model without a database.</summary>
public class CatalogueModelTests
{
    private static IModel Model()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only_no_connection")
            .Options;

        using var context = new ApplicationDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [TestCase(typeof(Category))]
    [TestCase(typeof(Product))]
    [TestCase(typeof(ProductVariant))]
    [TestCase(typeof(ProductImage))]
    [TestCase(typeof(StockMovement))]
    public void Every_catalogue_entity_belongs_to_a_shop(Type entity)
    {
        typeof(ITenantOwned).IsAssignableFrom(entity).ShouldBeTrue();
        Model().FindEntityType(entity)!.GetForeignKeys()
            .ShouldContain(fk => fk.PrincipalEntityType.ClrType == typeof(Store));
    }

    [TestCase(typeof(Product), nameof(Product.Price))]
    [TestCase(typeof(Product), nameof(Product.PromoPrice))]
    [TestCase(typeof(Product), nameof(Product.CostPrice))]
    [TestCase(typeof(ProductVariant), nameof(ProductVariant.Price))]
    public void Prices_are_stored_with_three_decimals(Type entity, string property)
    {
        var p = Model().FindEntityType(entity)!.FindProperty(property)!;
        p.GetPrecision().ShouldBe(18);
        p.GetScale().ShouldBe(3);
    }

    [TestCase(typeof(Product))]
    [TestCase(typeof(ProductVariant))]
    public void A_sku_is_unique_per_shop_only(Type entity)
    {
        var type = Model().FindEntityType(entity)!;

        type.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { "StoreId", "Sku" }))
            .IsUnique.ShouldBeTrue();
        type.GetIndexes()
            .Where(i => i.Properties.Count == 1 && i.Properties[0].Name == "Sku")
            .ShouldBeEmpty();
    }

    [TestCase(typeof(Category), typeof(Category), "ParentId")]
    [TestCase(typeof(Product), typeof(Category), "CategoryId")]
    [TestCase(typeof(ProductVariant), typeof(Product), "ProductId")]
    [TestCase(typeof(ProductImage), typeof(Product), "ProductId")]
    [TestCase(typeof(StockMovement), typeof(Product), "ProductId")]
    public void Links_inside_the_catalogue_stay_in_the_same_shop(Type dependent, Type principal, string foreignKey)
    {
        var fk = Model().FindEntityType(dependent)!.GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == principal && f.Properties[0].Name == foreignKey);

        fk.Properties.Select(p => p.Name).ShouldBe(new[] { foreignKey, "StoreId" });
        fk.PrincipalKey.Properties.Select(p => p.Name).ShouldBe(new[] { "Id", "StoreId" });
    }

    [Test]
    public void A_product_has_at_most_one_primary_image()
    {
        var index = Model().FindEntityType(typeof(ProductImage))!.GetIndexes()
            .Single(i => i.Name == "IX_ProductImages_ProductId_Primary");

        index.IsUnique.ShouldBeTrue();
        index.GetFilter().ShouldBe("\"IsPrimary\" = TRUE");
    }
}
