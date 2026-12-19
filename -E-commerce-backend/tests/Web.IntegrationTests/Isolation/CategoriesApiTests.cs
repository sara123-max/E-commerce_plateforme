using System.Net;
using CleanArchitecture.Application.Features.Catalogue.Categories;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Categories (US-014) through the API: tree rules, deletion rules, permissions, shop isolation.</summary>
public class CategoriesApiTests : CatalogueApiTestBase
{
    private const string Path = "/api/v1/categories";

    [Test]
    public async Task A_merchant_builds_a_category_tree()
    {
        var shop = await MerchantAsync("fashion");

        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        var men = await CreateCategoryAsync(shop.Token, "Homme", clothes.Id);
        await CreateCategoryAsync(shop.Token, "Femme", clothes.Id);

        men.ParentId.ShouldBe(clothes.Id);

        var list = await ReadAsync<List<CategoryDto>>(await GetWithTokenAsync(Path, shop.Token));
        list.Select(c => c.Name).ShouldBe(new[] { "Femme", "Homme", "Vêtements" });
        list.Single(c => c.Id == clothes.Id).ChildCount.ShouldBe(2);

        var details = await ReadAsync<CategoryDetailsDto>(await GetWithTokenAsync($"{Path}/{clothes.Id}", shop.Token));
        details.Children.Select(c => c.Name).ShouldBe(new[] { "Femme", "Homme" });
    }

    [Test]
    public async Task A_category_can_be_renamed_and_moved()
    {
        var shop = await MerchantAsync("fashion");
        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        var shoes = await CreateCategoryAsync(shop.Token, "Chaussures");

        var response = await SendAsync(HttpMethod.Put, $"{Path}/{shoes.Id}", shop.Token, new { name = "Chaussures homme", parentId = clothes.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var updated = await ReadAsync<CategoryDto>(response);
        updated.Name.ShouldBe("Chaussures homme");
        updated.ParentId.ShouldBe(clothes.Id);
    }

    [Test]
    public async Task A_category_cannot_be_moved_under_itself_or_its_descendants()
    {
        var shop = await MerchantAsync("fashion");
        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        var men = await CreateCategoryAsync(shop.Token, "Homme", clothes.Id);

        var underItself = await SendAsync(HttpMethod.Put, $"{Path}/{clothes.Id}", shop.Token, new { name = "Vêtements", parentId = clothes.Id });
        var underChild = await SendAsync(HttpMethod.Put, $"{Path}/{clothes.Id}", shop.Token, new { name = "Vêtements", parentId = men.Id });

        underItself.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        underChild.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(underChild, "parentId")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task The_tree_is_limited_in_depth()
    {
        var shop = await MerchantAsync("fashion");
        int? parentId = null;
        for (var level = 1; level <= CatalogueRules.MaxCategoryDepth; level++)
        {
            parentId = (await CreateCategoryAsync(shop.Token, $"Niveau {level}", parentId)).Id;
        }

        var tooDeep = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = "Trop profond", parentId });

        tooDeep.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(tooDeep, "parentId")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Two_sibling_categories_cannot_have_the_same_name()
    {
        var shop = await MerchantAsync("fashion");
        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        await CreateCategoryAsync(shop.Token, "Homme", clothes.Id);

        var duplicate = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = " homme ", parentId = clothes.Id });
        var elsewhere = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = "Homme", parentId = (int?)null });

        duplicate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(duplicate, "name")).ShouldNotBeEmpty();
        elsewhere.StatusCode.ShouldBe(HttpStatusCode.Created); // same name, other place: allowed
    }

    [Test]
    public async Task Validation_errors_are_reported_per_field()
    {
        var shop = await MerchantAsync("fashion");

        var response = await SendAsync(HttpMethod.Post, Path, shop.Token, new { name = "  ", parentId = (int?)null });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(response, "name")).ShouldContain("Le nom de la catégorie est obligatoire.");
    }

    [Test]
    public async Task A_category_with_sub_categories_or_products_cannot_be_deleted()
    {
        var shop = await MerchantAsync("fashion");
        var clothes = await CreateCategoryAsync(shop.Token, "Vêtements");
        var men = await CreateCategoryAsync(shop.Token, "Homme", clothes.Id);

        await using (var db = CreateContext(shop.StoreId))
        {
            var product = Product.Create("Chemise", "CH-001", 49.9m);
            product.MoveToCategory(men.Id);
            db.Products.Add(product);
            await db.SaveChangesAsync();
        }

        var withChildren = await SendAsync(HttpMethod.Delete, $"{Path}/{clothes.Id}", shop.Token);
        var withProducts = await SendAsync(HttpMethod.Delete, $"{Path}/{men.Id}", shop.Token);

        withChildren.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(withChildren))!.ShouldContain("sous-catégorie");
        withProducts.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(withProducts))!.ShouldContain("produit");
    }

    [Test]
    public async Task An_empty_category_is_deleted()
    {
        var shop = await MerchantAsync("fashion");
        var category = await CreateCategoryAsync(shop.Token, "Soldes");

        (await SendAsync(HttpMethod.Delete, $"{Path}/{category.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetWithTokenAsync($"{Path}/{category.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_shop_can_neither_see_nor_change_another_shops_categories()
    {
        var shopA = await MerchantAsync("boutique-a");
        var shopB = await MerchantAsync("boutique-b");
        var categoryA = await CreateCategoryAsync(shopA.Token, "Catégorie A");

        (await ReadAsync<List<CategoryDto>>(await GetWithTokenAsync(Path, shopB.Token))).ShouldBeEmpty();
        (await GetWithTokenAsync($"{Path}/{categoryA.Id}", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Path}/{categoryA.Id}", shopB.Token, new { name = "Piratée", parentId = (int?)null }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Path}/{categoryA.Id}", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Nor use it as a parent.
        var asParent = await SendAsync(HttpMethod.Post, Path, shopB.Token, new { name = "Enfant", parentId = categoryA.Id });
        asParent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FieldErrorsAsync(asParent, "parentId")).ShouldContain("La catégorie parente est introuvable.");

        // Shop A's category is untouched.
        (await ReadAsync<CategoryDetailsDto>(await GetWithTokenAsync($"{Path}/{categoryA.Id}", shopA.Token))).Name.ShouldBe("Catégorie A");
    }

    [TestCase(StoreRole.ProductManager, HttpStatusCode.Created)]
    [TestCase(StoreRole.Administrator, HttpStatusCode.Created)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Only_catalogue_roles_can_change_categories(StoreRole role, HttpStatusCode expected)
    {
        var shop = await MerchantAsync("fashion");
        var token = await StaffTokenAsync(shop.StoreId, role);

        (await GetWithTokenAsync(Path, token)).StatusCode.ShouldBe(HttpStatusCode.OK); // every role can read
        (await SendAsync(HttpMethod.Post, Path, token, new { name = "Nouveautés", parentId = (int?)null })).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task Anonymous_visitors_are_refused()
    {
        (await GetWithTokenAsync(Path, accessToken: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
