using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CleanArchitecture.Application.Features.Homepage;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.IntegrationTests.Media;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Home page editor (US-072, D55) and public home page (US-040) through the real API on the test database: the automatic
/// page until a first publish, sections / slides / featured products in the merchant's order, links that stay inside the
/// shop, images and products of the shop only, permissions, audit, and the clean-up of unused banner images.
/// </summary>
public class HomepageApiTests : StorefrontApiTestBase
{
    private const string Editor = "/api/v1/store/homepage";

    private static readonly object[] AllSectionsVisible =
    [
        new { type = "Slider", isVisible = true },
        new { type = "FeaturedProducts", isVisible = true },
        new { type = "Promotions", isVisible = true },
        new { type = "NewArrivals", isVisible = true },
    ];

    private async Task<HttpResponseMessage> UploadAsync(string? token, byte[] content, string fileName = "banniere.jpg")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Editor}/images") { Content = form };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await Client.SendAsync(request);
    }

    private async Task<HomepageImageDto> UploadImageAsync(string token, byte[]? content = null)
    {
        var response = await UploadAsync(token, content ?? TestImages.Jpeg(800, 300));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<HomepageImageDto>(response);
    }

    private Task<HttpResponseMessage> SaveAsync(string token, object? sections = null, object? slides = null, object? featuredProductIds = null) =>
        SendAsync(HttpMethod.Put, Editor, token, new
        {
            sections = sections ?? AllSectionsVisible,
            slides = slides ?? Array.Empty<object>(),
            featuredProductIds = featuredProductIds ?? Array.Empty<int>(),
        });

    private async Task<HomepageEditorDto> EditorAsync(string token)
    {
        var response = await GetWithTokenAsync(Editor, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<HomepageEditorDto>(response);
    }

    private async Task<PublicHomepageDto> PublicAsync(string subdomain)
    {
        var response = await ShopAsync(HttpMethod.Get, subdomain, "/homepage");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<PublicHomepageDto>(response);
    }

    /// <summary>A product of the shop with one photo (600 × 600).</summary>
    private async Task<int> ProductWithPhotoAsync(string token, string sku, string name)
    {
        var product = await CreateProductAsync(token, sku, name);
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(TestImages.Jpeg(600, 600));
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "photo.jpg");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/products/{product.Id}/images") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await Client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return product.Id;
    }

    private Task<HttpResponseMessage> CopyPhotoAsync(string token, int productId) =>
        SendAsync(HttpMethod.Post, $"{Editor}/images/from-product", token, new { productId });

    /// <summary>The file on disk behind an address "/media/{key}".</summary>
    private string FileOf(string url) =>
        Path.Combine(Factory.MediaRoot, url["/media/".Length..].Replace('/', Path.DirectorySeparatorChar));

    [Test]
    public async Task A_shop_that_never_published_keeps_the_automatic_page()
    {
        var shop = await MerchantAsync("fashion");

        var editor = await EditorAsync(shop.Token);

        editor.IsCustomized.ShouldBeFalse();
        editor.ShowsAutomaticPage.ShouldBeTrue();
        editor.PublishedAt.ShouldBeNull();
        editor.Sections.Select(s => (s.Type, s.IsVisible)).ShouldBe(new[]
        {
            (HomepageSectionType.Slider, true), (HomepageSectionType.FeaturedProducts, true),
            (HomepageSectionType.NewArrivals, true), (HomepageSectionType.Promotions, true),
        });
        editor.Slides.ShouldBeEmpty();
        editor.FeaturedProducts.ShouldBeEmpty();

        var page = await PublicAsync("fashion");
        page.Sections.ShouldBe(new[]
        {
            HomepageSectionType.Slider, HomepageSectionType.FeaturedProducts,
            HomepageSectionType.NewArrivals, HomepageSectionType.Promotions,
        });
        page.Slides.ShouldBeEmpty(); // the storefront shows its automatic banner
        page.FeaturedProducts.ShouldBeEmpty();
    }

    [Test]
    public async Task The_owner_publishes_slides_featured_products_and_section_order_and_visitors_see_them()
    {
        var shop = await MerchantAsync("fashion");
        var dresses = await CreateCategoryAsync(shop.Token, "Robes");
        var jasmine = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine", initialStock: 3, categoryId: dresses.Id);
        var hidden = await CreateProductAsync(shop.Token, "R-02", "Robe cachée", status: "Inactive");
        var kaftan = await CreateProductAsync(shop.Token, "K-01", "Kaftan Medina", initialStock: 2);
        var banner = await UploadImageAsync(shop.Token, TestImages.Jpeg(2400, 1000));
        var second = await UploadImageAsync(shop.Token);

        banner.ShouldSatisfyAllConditions(
            i => (i.Width, i.Height).ShouldBe((1920, 800)), // reduced to 1920 px
            i => i.Url.ShouldStartWith($"/media/stores/{shop.StoreId}/homepage/"),
            i => i.Url.ShouldNotContain("banniere")); // the uploaded name never becomes part of a path
        TestImages.SizeOf(await (await Client.GetAsync(banner.ThumbnailUrl)).Content.ReadAsByteArrayAsync()).ShouldBe((480, 200));

        var response = await SaveAsync(shop.Token,
            sections: new object[]
            {
                new { type = "FeaturedProducts", isVisible = true },
                new { type = "Slider", isVisible = true },
                new { type = "Promotions", isVisible = false },
                new { type = "NewArrivals", isVisible = true },
            },
            slides: new object[]
            {
                new { imageId = banner.Id, title = "  Collection été  ", text = "Lin et coton", buttonLabel = "Voir les robes", linkType = "Category", linkCategoryId = dresses.Id, textPosition = "FarRight", imageFocus = "Bottom" },
                new { imageId = second.Id, title = (string?)null, text = (string?)null, buttonLabel = (string?)null },
            },
            featuredProductIds: new[] { kaftan.Id, hidden.Id, jasmine.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var editor = await ReadAsync<HomepageEditorDto>(response);
        editor.IsCustomized.ShouldBeTrue();
        editor.ShowsAutomaticPage.ShouldBeFalse();
        editor.PublishedAt.ShouldNotBeNull();
        editor.Sections.Select(s => (s.Type, s.IsVisible)).ShouldBe(new[]
        {
            (HomepageSectionType.FeaturedProducts, true), (HomepageSectionType.Slider, true),
            (HomepageSectionType.Promotions, false), (HomepageSectionType.NewArrivals, true),
        });
        editor.Slides.Select(s => (s.Image.Id, s.Title, s.ButtonLabel)).ShouldBe(new[]
        {
            (banner.Id, (string?)"Collection été", (string?)"Voir les robes"), (second.Id, (string?)null, (string?)null),
        });
        editor.Slides[0].Link.ShouldBe(new HomepageLinkDto(HomepageLinkType.Category, dresses.Id, null));
        editor.Slides[1].Link.ShouldBeNull();
        // The text position is kept; a slide sent without one keeps the original place (left).
        editor.Slides.Select(s => s.TextPosition).ShouldBe(new[] { HomepageTextPosition.FarRight, HomepageTextPosition.Left });
        // The editor lists every picked product, with its status (the hidden one is flagged, not dropped).
        editor.FeaturedProducts.Select(p => (p.Name, p.Status)).ShouldBe(new[]
        {
            ("Kaftan Medina", ProductStatus.Active), ("Robe cachée", ProductStatus.Inactive), ("Robe Jasmine", ProductStatus.Active),
        });
        var reread = await EditorAsync(shop.Token);
        reread.Sections.ShouldBe(editor.Sections);
        reread.Slides.Select(s => s.Image.Id).ShouldBe(new[] { banner.Id, second.Id });
        reread.FeaturedProducts.Select(p => p.ProductId).ShouldBe(new[] { kaftan.Id, hidden.Id, jasmine.Id });

        // Visitors: visible sections in order, the slides, and only the ACTIVE featured products in order.
        var page = await PublicAsync("fashion");
        page.Sections.ShouldBe(new[] { HomepageSectionType.FeaturedProducts, HomepageSectionType.Slider, HomepageSectionType.NewArrivals });
        page.Slides.Select(s => (s.ImageUrl, s.Title, s.Text)).ShouldBe(new[]
        {
            (banner.Url, (string?)"Collection été", (string?)"Lin et coton"), (second.Url, (string?)null, (string?)null),
        });
        page.Slides[0].Link.ShouldBe(new HomepageLinkDto(HomepageLinkType.Category, dresses.Id, null));
        page.Slides[0].TextPosition.ShouldBe(HomepageTextPosition.FarRight);
        // The part of the image kept when the banner crops it; centre when not chosen.
        page.Slides.Select(s => s.ImageFocus).ShouldBe(new[] { HomepageImageFocus.Bottom, HomepageImageFocus.Center });
        editor.Slides[0].ImageFocus.ShouldBe(HomepageImageFocus.Bottom);
        page.FeaturedProducts.Select(p => p.Name).ShouldBe(new[] { "Kaftan Medina", "Robe Jasmine" });
        page.FeaturedProducts.ShouldAllBe(p => p.InStock);

        // Audited in the shop's log.
        await using var db = CreateContext(storeId: null);
        var audit = await db.AuditLogs.SingleAsync(a => a.Action == AuditActions.HomepageUpdated);
        audit.StoreId.ShouldBe(shop.StoreId);
        // Stored as jsonb (PostgreSQL rewrites the spacing): read it as JSON.
        using var details = JsonDocument.Parse(audit.NewValues.ShouldNotBeNull());
        details.RootElement.GetProperty("hiddenSections").EnumerateArray().Select(e => e.GetString())
            .ShouldBe(new[] { "Promotions" });
    }

    [Test]
    public async Task The_shop_can_go_back_to_the_automatic_page_and_keeps_its_own_page()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine");
        var image = await UploadImageAsync(shop.Token);
        Task<HttpResponseMessage> Automatic(bool enabled) =>
            SendAsync(HttpMethod.Put, $"{Editor}/automatic", shop.Token, new { enabled });

        // Nothing published yet: the automatic page is already shown.
        var tooEarly = await Automatic(true);
        tooEarly.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await SaveAsync(shop.Token,
            sections: new object[]
            {
                new { type = "FeaturedProducts", isVisible = true }, new { type = "Slider", isVisible = true },
                new { type = "Promotions", isVisible = false }, new { type = "NewArrivals", isVisible = true },
            },
            slides: new object[] { new { imageId = image.Id, title = "Été" } },
            featuredProductIds: new[] { product.Id })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var on = await Automatic(true);
        on.StatusCode.ShouldBe(HttpStatusCode.OK, await on.Content.ReadAsStringAsync());
        var editor = await ReadAsync<HomepageEditorDto>(on);
        editor.ShowsAutomaticPage.ShouldBeTrue();
        editor.IsCustomized.ShouldBeTrue();
        editor.Slides.Count.ShouldBe(1); // the own page is kept
        editor.FeaturedProducts.Count.ShouldBe(1);

        var automatic = await PublicAsync("fashion");
        automatic.Sections.ShouldBe(new[]
        {
            HomepageSectionType.Slider, HomepageSectionType.FeaturedProducts,
            HomepageSectionType.NewArrivals, HomepageSectionType.Promotions,
        });
        automatic.Slides.ShouldBeEmpty();
        automatic.FeaturedProducts.ShouldBeEmpty();

        // Back to the own page, exactly as it was.
        (await ReadAsync<HomepageEditorDto>(await Automatic(false))).ShowsAutomaticPage.ShouldBeFalse();
        var own = await PublicAsync("fashion");
        own.Sections.ShouldBe(new[] { HomepageSectionType.FeaturedProducts, HomepageSectionType.Slider, HomepageSectionType.NewArrivals });
        own.Slides.Single().Title.ShouldBe("Été");

        // Publishing also puts the own page online again.
        (await Automatic(true)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var republished = await ReadAsync<HomepageEditorDto>(await SaveAsync(shop.Token,
            slides: new object[] { new { imageId = image.Id, title = "Été" } }));
        republished.ShowsAutomaticPage.ShouldBeFalse();
        (await PublicAsync("fashion")).Slides.Count.ShouldBe(1);

        await using var db = CreateContext(storeId: null);
        (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.HomepageAutomaticEnabled && a.StoreId == shop.StoreId)).ShouldBe(2);
        (await db.AuditLogs.CountAsync(a => a.Action == AuditActions.HomepageAutomaticDisabled)).ShouldBe(1);
    }

    [Test]
    public async Task A_slide_can_be_a_collage_of_product_photos_and_uploaded_images()
    {
        var shop = await MerchantAsync("fashion");
        var bracelet = await ProductWithPhotoAsync(shop.Token, "B-01", "Bracelet");
        var necklace = await ProductWithPhotoAsync(shop.Token, "C-01", "Collier");
        var uploaded = await UploadImageAsync(shop.Token);

        var copyResponse = await CopyPhotoAsync(shop.Token, bracelet);
        copyResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await copyResponse.Content.ReadAsStringAsync());
        var copy = await ReadAsync<HomepageImageDto>(copyResponse);
        copy.Url.ShouldStartWith($"/media/stores/{shop.StoreId}/homepage/");
        (copy.Width, copy.Height).ShouldBe((600, 600));
        File.Exists(FileOf(copy.Url)).ShouldBeTrue();
        File.Exists(FileOf(copy.ThumbnailUrl)).ShouldBeTrue();
        // The same photo again: the same copy, no new file.
        (await ReadAsync<HomepageImageDto>(await CopyPhotoAsync(shop.Token, bracelet))).Id.ShouldBe(copy.Id);
        var second = await ReadAsync<HomepageImageDto>(await CopyPhotoAsync(shop.Token, necklace));

        var response = await SaveAsync(shop.Token, slides: new object[]
        {
            new { imageId = 0, imageIds = new[] { copy.Id, uploaded.Id, second.Id }, title = "Bijoux", textPosition = "Center" },
            new { imageId = uploaded.Id },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var editor = await ReadAsync<HomepageEditorDto>(response);
        editor.Slides[0].Images.Select(i => i.Id).ShouldBe(new[] { copy.Id, uploaded.Id, second.Id });
        editor.Slides[0].Image.Id.ShouldBe(copy.Id);
        editor.Slides[1].Images.Select(i => i.Id).ShouldBe(new[] { uploaded.Id });

        var page = await PublicAsync("fashion");
        page.Slides[0].Images.Select(i => i.Url).ShouldBe(new[] { copy.Url, uploaded.Url, second.Url });
        page.Slides[0].ImageUrl.ShouldBe(copy.Url);
        page.Slides[1].Images.Select(i => i.Url).ShouldBe(new[] { uploaded.Url });

        // The slide keeps its copy when the product is deleted.
        (await SendAsync(HttpMethod.Delete, $"/api/v1/products/{bracelet}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PublicAsync("fashion")).Slides[0].Images.Count.ShouldBe(3);
        File.Exists(FileOf(copy.Url)).ShouldBeTrue();
    }

    [Test]
    public async Task A_collage_needs_different_images_three_at_most_and_photos_of_the_shop()
    {
        var shop = await MerchantAsync("fashion");
        var a = await UploadImageAsync(shop.Token);
        var b = await UploadImageAsync(shop.Token);
        var c = await UploadImageAsync(shop.Token);
        var d = await UploadImageAsync(shop.Token);

        var twice = await SaveAsync(shop.Token, slides: new object[] { new { imageId = 0, imageIds = new[] { a.Id, a.Id } } });
        var four = await SaveAsync(shop.Token, slides: new object[] { new { imageId = 0, imageIds = new[] { a.Id, b.Id, c.Id, d.Id } } });

        (await FieldErrorsAsync(twice, "slides[0].image")).ShouldBe(new[] { "Choisissez des images différentes pour le collage." });
        (await FieldErrorsAsync(four, "slides[0].image")).ShouldBe(new[] { "Un collage a 3 images au maximum." });

        var noPhoto = await CreateProductAsync(shop.Token, "N-01", "Sans photo");
        var refused = await CopyPhotoAsync(shop.Token, noPhoto.Id);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var deco = await MerchantAsync("deco");
        var vase = await ProductWithPhotoAsync(deco.Token, "VA-01", "Vase");
        (await CopyPhotoAsync(shop.Token, vase)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_hidden_slider_or_featured_section_sends_nothing_to_visitors()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine");
        var image = await UploadImageAsync(shop.Token);

        (await SaveAsync(shop.Token,
            sections: new object[]
            {
                new { type = "Slider", isVisible = false },
                new { type = "FeaturedProducts", isVisible = false },
                new { type = "Promotions", isVisible = true },
                new { type = "NewArrivals", isVisible = true },
            },
            slides: new object[] { new { imageId = image.Id } },
            featuredProductIds: new[] { product.Id })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var page = await PublicAsync("fashion");
        page.Sections.ShouldBe(new[] { HomepageSectionType.Promotions, HomepageSectionType.NewArrivals });
        page.Slides.ShouldBeEmpty();
        page.FeaturedProducts.ShouldBeEmpty();

        // The merchant's choices are kept for later.
        var editor = await EditorAsync(shop.Token);
        editor.Slides.Count.ShouldBe(1);
        editor.FeaturedProducts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_button_whose_target_was_hidden_or_deleted_leads_to_the_catalogue()
    {
        var shop = await MerchantAsync("fashion");
        var category = await CreateCategoryAsync(shop.Token, "Robes");
        var product = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine");
        var image = await UploadImageAsync(shop.Token);

        (await SaveAsync(shop.Token, slides: new object[]
        {
            new { imageId = image.Id, buttonLabel = "Robes", linkType = "Category", linkCategoryId = category.Id },
            new { imageId = image.Id, buttonLabel = "La robe", linkType = "Product", linkProductId = product.Id },
            new { imageId = image.Id, buttonLabel = "Promos", linkType = "Promotions" },
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await SendAsync(HttpMethod.Delete, $"/api/v1/categories/{category.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var db = CreateContext(shop.StoreId))
        {
            (await db.Products.SingleAsync(p => p.Id == product.Id)).SetStatus(ProductStatus.Inactive);
            await db.SaveChangesAsync();
        }

        var links = (await PublicAsync("fashion")).Slides.Select(s => s.Link).ToList();
        links.ShouldBe(new HomepageLinkDto?[]
        {
            new(HomepageLinkType.Catalogue, null, null),
            new(HomepageLinkType.Catalogue, null, null),
            new(HomepageLinkType.Promotions, null, null),
        });
    }

    [Test]
    public async Task Deleting_a_featured_product_removes_it_from_the_home_page()
    {
        var shop = await MerchantAsync("fashion");
        var kept = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine");
        var deleted = await CreateProductAsync(shop.Token, "R-02", "Robe Nour");
        (await SaveAsync(shop.Token, featuredProductIds: new[] { deleted.Id, kept.Id })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await SendAsync(HttpMethod.Delete, $"/api/v1/products/{deleted.Id}", shop.Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await EditorAsync(shop.Token)).FeaturedProducts.Select(p => p.ProductId).ShouldBe(new[] { kept.Id });
        (await PublicAsync("fashion")).FeaturedProducts.Select(p => p.Id).ShouldBe(new[] { kept.Id });
    }

    [Test]
    public async Task Invalid_pages_are_refused_with_a_message_on_the_field_and_nothing_changes()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "R-01", "Robe Jasmine");
        var image = await UploadImageAsync(shop.Token);

        var missingSection = await SaveAsync(shop.Token, sections: AllSectionsVisible.Take(3).ToArray());
        var twice = await SaveAsync(shop.Token, sections: new object[]
        {
            new { type = "Slider", isVisible = true }, new { type = "Slider", isVisible = false },
            new { type = "Promotions", isVisible = true }, new { type = "NewArrivals", isVisible = true },
        });
        var notEditable = await SaveAsync(shop.Token, sections: new object[]
        {
            new { type = "Slider", isVisible = true }, new { type = "FeaturedProducts", isVisible = true },
            new { type = "Promotions", isVisible = true }, new { type = "CategoryShowcase", isVisible = true },
        });
        var tooManySlides = await SaveAsync(shop.Token, slides: Enumerable.Range(0, 6).Select(_ => new { imageId = image.Id }).ToArray());
        var badSlides = await SaveAsync(shop.Token, slides: new object[]
        {
            new { imageId = 0 },
            new { imageId = image.Id, title = new string('a', 81) },
            new { imageId = image.Id, linkType = "Catalogue" }, // a link without button text
            new { imageId = image.Id, buttonLabel = "Voir", linkType = "Category" }, // which category?
            new { imageId = image.Id, buttonLabel = "Voir", linkType = "Category", linkCategoryId = 999_999 },
        });
        var unknownImage = await SaveAsync(shop.Token, slides: new object[] { new { imageId = 999_999 } });
        var duplicated = await SaveAsync(shop.Token, featuredProductIds: new[] { product.Id, product.Id });
        var tooMany = await SaveAsync(shop.Token, featuredProductIds: Enumerable.Range(1, 13).ToArray());
        var unknownProduct = await SaveAsync(shop.Token, featuredProductIds: new[] { 999_999 });

        (await FieldErrorsAsync(missingSection, "sections")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(twice, "sections")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(notEditable, "sections")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(tooManySlides, "slides")).ShouldBe(new[] { "5 diapositives au maximum." });
        // One response is read once: its errors, field by field.
        var slideErrors = (await ReadAsync<HttpValidationProblemDetails>(badSlides)).Errors;
        slideErrors.ShouldContainKey("slides[0].image");
        slideErrors.ShouldContainKey("slides[1].title");
        slideErrors["slides[2].buttonLabel"].ShouldBe(new[] { "Écrivez le texte du bouton." });
        slideErrors.ShouldContainKey("slides[3].link");
        (await FieldErrorsAsync(unknownImage, "slides[0].image")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(duplicated, "featuredProducts")).ShouldBe(new[] { "Un produit ne peut être choisi qu'une seule fois." });
        (await FieldErrorsAsync(tooMany, "featuredProducts")).ShouldBe(new[] { "12 produits vedettes au maximum." });
        (await FieldErrorsAsync(unknownProduct, "featuredProducts")).ShouldBe(new[] { "Un des produits choisis n'existe plus." });

        // The unknown category is caught once the form itself is valid.
        var unknownCategory = await SaveAsync(shop.Token, slides: new object[]
        {
            new { imageId = image.Id, buttonLabel = "Voir", linkType = "Category", linkCategoryId = 999_999 },
        });
        (await FieldErrorsAsync(unknownCategory, "slides[0].link")).ShouldBe(new[] { "Cette catégorie n'existe plus." });

        (await EditorAsync(shop.Token)).IsCustomized.ShouldBeFalse();
    }

    [Test]
    public async Task Images_and_products_of_another_shop_cannot_be_used()
    {
        var fashion = await MerchantAsync("fashion");
        var deco = await MerchantAsync("deco");
        var decoImage = await UploadImageAsync(deco.Token);
        var decoProduct = await CreateProductAsync(deco.Token, "VA-01", "Vase en terre");
        var decoCategory = await CreateCategoryAsync(deco.Token, "Vases");
        var fashionImage = await UploadImageAsync(fashion.Token);

        var foreignImage = await SaveAsync(fashion.Token, slides: new object[] { new { imageId = decoImage.Id } });
        var foreignProduct = await SaveAsync(fashion.Token, featuredProductIds: new[] { decoProduct.Id });
        var foreignLinkProduct = await SaveAsync(fashion.Token, slides: new object[]
        {
            new { imageId = fashionImage.Id, buttonLabel = "Voir", linkType = "Product", linkProductId = decoProduct.Id },
        });
        var foreignLinkCategory = await SaveAsync(fashion.Token, slides: new object[]
        {
            new { imageId = fashionImage.Id, buttonLabel = "Voir", linkType = "Category", linkCategoryId = decoCategory.Id },
        });

        (await FieldErrorsAsync(foreignImage, "slides[0].image")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(foreignProduct, "featuredProducts")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(foreignLinkProduct, "slides[0].link")).ShouldBe(new[] { "Ce produit n'existe plus." });
        (await FieldErrorsAsync(foreignLinkCategory, "slides[0].link")).ShouldBe(new[] { "Cette catégorie n'existe plus." });

        // Each shop's page stays its own.
        (await SaveAsync(deco.Token, slides: new object[] { new { imageId = decoImage.Id } })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PublicAsync("fashion")).Slides.ShouldBeEmpty();
        (await PublicAsync("deco")).Slides.Single().ImageUrl.ShouldBe(decoImage.Url);
    }

    [Test]
    public async Task Only_the_owner_and_the_administrator_edit_the_home_page_and_visitors_need_no_account()
    {
        var shop = await MerchantAsync("fashion");
        var admin = await StaffTokenAsync(shop.StoreId, StoreRole.Administrator);
        var products = await StaffTokenAsync(shop.StoreId, StoreRole.ProductManager);

        (await GetWithTokenAsync(Editor, admin)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SaveAsync(admin)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await UploadAsync(admin, TestImages.Jpeg(400, 200))).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await GetWithTokenAsync(Editor, products)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(HttpMethod.Put, $"{Editor}/automatic", products, new { enabled = true })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SaveAsync(products)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await UploadAsync(products, TestImages.Jpeg(400, 200))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetWithTokenAsync(Editor, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await ShopAsync(HttpMethod.Get, "fashion", "/homepage")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Wrong_files_are_refused_and_nothing_is_stored()
    {
        var shop = await MerchantAsync("fashion");
        var jpeg = TestImages.Jpeg(400, 300);
        // The media folder is shared by the tests of this class (and shop ids restart): count its files.
        var filesBefore = Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories).Length;

        var text = await UploadAsync(shop.Token, "pas une image"u8.ToArray());
        var damaged = await UploadAsync(shop.Token, jpeg[..(jpeg.Length / 2)]);
        var tooBig = await UploadAsync(shop.Token, new byte[5 * 1024 * 1024 + 1]);

        (await FieldErrorsAsync(text, "file")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(damaged, "file")).ShouldNotBeEmpty();
        (await FieldErrorsAsync(tooBig, "file")).ShouldNotBeEmpty();

        await using var db = CreateContext(shop.StoreId);
        (await db.HomepageImages.CountAsync()).ShouldBe(0);
        Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories).Length.ShouldBe(filesBefore);
    }

    [Test]
    public async Task Removed_and_old_unused_banner_images_are_deleted_with_their_files()
    {
        var shop = await MerchantAsync("fashion");
        var first = await UploadImageAsync(shop.Token);
        var second = await UploadImageAsync(shop.Token);
        (await SaveAsync(shop.Token, slides: new object[] { new { imageId = first.Id }, new { imageId = second.Id } }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        // An upload that is never published…
        var forgotten = await UploadImageAsync(shop.Token);

        // …is kept for a day (the merchant may still be editing), then removed at the next upload or publish.
        (await SaveAsync(shop.Token, slides: new object[] { new { imageId = first.Id }, new { imageId = second.Id } }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        File.Exists(FileOf(forgotten.Url)).ShouldBeTrue();

        Factory.Clock.Now = Factory.Clock.Now.AddDays(1).AddMinutes(1);

        // The merchant removes the second slide: its image goes at once; the forgotten upload is old enough to go too.
        (await SaveAsync(shop.Token, slides: new object[] { new { imageId = first.Id } })).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var db = CreateContext(shop.StoreId);
        (await db.HomepageImages.Select(i => i.Id).ToListAsync()).ShouldBe(new[] { first.Id });
        File.Exists(FileOf(first.Url)).ShouldBeTrue();
        File.Exists(FileOf(second.Url)).ShouldBeFalse();
        File.Exists(FileOf(second.ThumbnailUrl)).ShouldBeFalse();
        File.Exists(FileOf(forgotten.Url)).ShouldBeFalse();
    }

    [Test]
    public async Task A_shop_keeps_a_limited_number_of_banner_images()
    {
        var shop = await MerchantAsync("fashion");
        var small = TestImages.Jpeg(40, 20);
        for (var i = 0; i < HomepageRules.MaxStoredImages; i++)
        {
            await UploadImageAsync(shop.Token, small);
        }

        var refused = await UploadAsync(shop.Token, small);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(refused)).ShouldNotBeNull().ShouldContain($"{HomepageRules.MaxStoredImages} images");

        // A day later the unused uploads are cleaned and uploading works again.
        Factory.Clock.Now = Factory.Clock.Now.AddDays(1).AddMinutes(1);
        (await UploadAsync(shop.Token, small)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await using var db = CreateContext(shop.StoreId);
        (await db.HomepageImages.CountAsync()).ShouldBe(1);
    }
}
