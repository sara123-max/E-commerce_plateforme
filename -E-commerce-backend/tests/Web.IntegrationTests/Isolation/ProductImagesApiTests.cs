using System.Net;
using System.Net.Http.Headers;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.Catalogue.Images;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Web.IntegrationTests.Media;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Product images (US-018, D20) through the API, on PostgreSQL, files in a temporary folder.</summary>
public class ProductImagesApiTests : CatalogueApiTestBase
{
    private static string Images(int productId) => $"/api/v1/products/{productId}/images";

    private async Task<HttpResponseMessage> UploadAsync(
        string? token, int productId, byte[] content, string fileName = "photo.jpg", string contentType = "image/jpeg")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, Images(productId)) { Content = form };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await Client.SendAsync(request);
    }

    private async Task<ProductImageDto> UploadImageAsync(string token, int productId, byte[]? content = null)
    {
        var response = await UploadAsync(token, productId, content ?? TestImages.Jpeg(60, 40));
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<ProductImageDto>(response);
    }

    private async Task<IReadOnlyList<ProductImageDto>> GalleryAsync(string token, int productId) =>
        await ReadAsync<List<ProductImageDto>>(await GetWithTokenAsync(Images(productId), token));

    /// <summary>The file on disk behind an address "/media/{key}".</summary>
    private string FileOf(string url) =>
        Path.Combine(Factory.MediaRoot, url["/media/".Length..].Replace('/', Path.DirectorySeparatorChar));

    [Test]
    public async Task An_uploaded_photo_is_resized_gets_a_thumbnail_and_becomes_the_primary_image()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");

        var response = await UploadAsync(shop.Token, product.Id, TestImages.Jpeg(2400, 1200), fileName: "chemise bleue.jpg");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var image = await ReadAsync<ProductImageDto>(response);
        image.ShouldSatisfyAllConditions(
            i => (i.Width, i.Height).ShouldBe((1600, 800)),
            i => i.IsPrimary.ShouldBeTrue(),
            i => i.FileName.ShouldBe("chemise bleue.jpg"),
            i => i.Url.ShouldStartWith($"/media/stores/{shop.StoreId}/products/{product.Id}/"),
            i => i.Url.ShouldEndWith(".jpg"),
            i => i.Url.ShouldNotContain("chemise")); // the uploaded name never becomes part of a path

        // The browser can load both files from the API.
        var file = await Client.GetAsync(image.Url);
        file.StatusCode.ShouldBe(HttpStatusCode.OK);
        file.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        TestImages.SizeOf(await file.Content.ReadAsByteArrayAsync()).ShouldBe((1600, 800));
        var thumbnail = await Client.GetAsync(image.ThumbnailUrl);
        TestImages.SizeOf(await thumbnail.Content.ReadAsByteArrayAsync()).ShouldBe((400, 200));

        // Product details list the gallery; the product list shows the thumbnail.
        var details = await ReadAsync<ProductDetailsDto>(await GetWithTokenAsync($"/api/v1/products/{product.Id}", shop.Token));
        details.Images.Select(i => i.Id).ShouldBe(new[] { image.Id });
        var list = await ReadAsync<PagedResult<ProductListItemDto>>(await GetWithTokenAsync("/api/v1/products", shop.Token));
        list.Items.Single().ThumbnailUrl.ShouldBe(image.ThumbnailUrl);
    }

    [Test]
    public async Task A_png_is_accepted_and_kept_as_a_png()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");

        var response = await UploadAsync(shop.Token, product.Id, TestImages.Png(300, 200), "logo.png", "image/png");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var image = await ReadAsync<ProductImageDto>(response);
        image.Url.ShouldEndWith(".png");
        (image.Width, image.Height).ShouldBe((300, 200)); // never enlarged
    }

    [Test]
    public async Task Files_that_are_not_jpg_or_png_images_are_refused_and_nothing_is_stored()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var jpeg = TestImages.Jpeg(400, 300);
        var filesBefore = Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories);

        // The name and type announced by the browser are not trusted: only the content counts.
        var text = await UploadAsync(shop.Token, product.Id, "pas une image"u8.ToArray(), "photo.jpg");
        var gif = await UploadAsync(shop.Token, product.Id, "GIF89a\u0001\u0000\u0001\u0000"u8.ToArray(), "anim.gif", "image/gif");
        var damaged = await UploadAsync(shop.Token, product.Id, jpeg[..(jpeg.Length / 2)]);
        var empty = await UploadAsync(shop.Token, product.Id, []);
        var tooBig = await UploadAsync(shop.Token, product.Id, new byte[5 * 1024 * 1024 + 1]);

        (await FieldErrorsAsync(text, "file")).ShouldBe(new[] { ProductImageMessages.WrongFormat });
        (await FieldErrorsAsync(gif, "file")).ShouldBe(new[] { ProductImageMessages.WrongFormat });
        (await FieldErrorsAsync(damaged, "file")).ShouldBe(new[] { ProductImageMessages.NotAnImage });
        (await FieldErrorsAsync(empty, "file")).ShouldBe(new[] { ProductImageMessages.Missing });
        (await FieldErrorsAsync(tooBig, "file")).ShouldBe(new[] { ProductImageMessages.TooLarge });

        await using var db = CreateContext(shop.StoreId);
        (await db.ProductImages.CountAsync()).ShouldBe(0);
        Directory.GetFiles(Factory.MediaRoot, "*", SearchOption.AllDirectories).Length.ShouldBe(filesBefore.Length);
    }

    [Test]
    public async Task A_product_has_at_most_10_images()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        for (var i = 0; i < 10; i++)
        {
            await UploadImageAsync(shop.Token, product.Id);
        }

        var eleventh = await UploadAsync(shop.Token, product.Id, TestImages.Jpeg(60, 40));

        eleventh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetailAsync(eleventh))!.ShouldContain("10 images");
        (await GalleryAsync(shop.Token, product.Id)).Count.ShouldBe(10);
    }

    [Test]
    public async Task The_primary_image_and_the_order_can_be_changed()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var first = await UploadImageAsync(shop.Token, product.Id);
        var second = await UploadImageAsync(shop.Token, product.Id);
        var third = await UploadImageAsync(shop.Token, product.Id);

        var primary = await SendAsync(HttpMethod.Put, $"{Images(product.Id)}/{third.Id}/primary", shop.Token);
        primary.StatusCode.ShouldBe(HttpStatusCode.OK, await primary.Content.ReadAsStringAsync());
        (await ReadAsync<List<ProductImageDto>>(primary)).Where(i => i.IsPrimary).Select(i => i.Id).ShouldBe(new[] { third.Id });

        var reorder = await SendAsync(HttpMethod.Put, $"{Images(product.Id)}/order", shop.Token,
            new { imageIds = new[] { third.Id, first.Id, second.Id } });
        reorder.StatusCode.ShouldBe(HttpStatusCode.OK, await reorder.Content.ReadAsStringAsync());
        (await GalleryAsync(shop.Token, product.Id)).Select(i => i.Id).ShouldBe(new[] { third.Id, first.Id, second.Id });

        // Every image, each once.
        var incomplete = await SendAsync(HttpMethod.Put, $"{Images(product.Id)}/order", shop.Token,
            new { imageIds = new[] { first.Id, second.Id } });
        (await FieldErrorsAsync(incomplete, "imageIds")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Deleting_the_primary_image_promotes_the_next_one_and_removes_the_files()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var first = await UploadImageAsync(shop.Token, product.Id);
        var second = await UploadImageAsync(shop.Token, product.Id);
        File.Exists(FileOf(first.Url)).ShouldBeTrue();

        var response = await SendAsync(HttpMethod.Delete, $"{Images(product.Id)}/{first.Id}", shop.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var gallery = await GalleryAsync(shop.Token, product.Id);
        gallery.Single().ShouldSatisfyAllConditions(i => i.Id.ShouldBe(second.Id), i => i.IsPrimary.ShouldBeTrue());
        File.Exists(FileOf(first.Url)).ShouldBeFalse();
        File.Exists(FileOf(first.ThumbnailUrl)).ShouldBeFalse();
        (await Client.GetAsync(first.Url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deleting_a_product_also_removes_its_image_files()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var image = await UploadImageAsync(shop.Token, product.Id);

        var response = await SendAsync(HttpMethod.Delete, $"/api/v1/products/{product.Id}", shop.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        File.Exists(FileOf(image.Url)).ShouldBeFalse();
        File.Exists(FileOf(image.ThumbnailUrl)).ShouldBeFalse();
    }

    [TestCase(StoreRole.Administrator, HttpStatusCode.Created)]
    [TestCase(StoreRole.ProductManager, HttpStatusCode.Created)]
    [TestCase(StoreRole.OrderManager, HttpStatusCode.Forbidden)]
    [TestCase(StoreRole.CustomerService, HttpStatusCode.Forbidden)]
    public async Task Only_roles_that_edit_products_can_change_images(StoreRole role, HttpStatusCode expected)
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");
        var staff = await StaffTokenAsync(shop.StoreId, role);

        (await UploadAsync(staff, product.Id, TestImages.Jpeg(60, 40))).StatusCode.ShouldBe(expected);
        (await GetWithTokenAsync(Images(product.Id), staff)).StatusCode.ShouldBe(HttpStatusCode.OK); // every role reads
    }

    [Test]
    public async Task An_anonymous_visitor_cannot_upload()
    {
        var shop = await MerchantAsync("fashion");
        var product = await CreateProductAsync(shop.Token, "CH-01");

        (await UploadAsync(token: null, product.Id, TestImages.Jpeg(60, 40))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Another_shop_can_neither_see_nor_change_the_images()
    {
        var shopA = await MerchantAsync("fashion");
        var shopB = await MerchantAsync("deco");
        var productA = await CreateProductAsync(shopA.Token, "CH-01");
        var imageA = await UploadImageAsync(shopA.Token, productA.Id);

        (await GetWithTokenAsync(Images(productA.Id), shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UploadAsync(shopB.Token, productA.Id, TestImages.Jpeg(60, 40))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Images(productA.Id)}/{imageA.Id}/primary", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Put, $"{Images(productA.Id)}/order", shopB.Token, new { imageIds = new[] { imageA.Id } }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{Images(productA.Id)}/{imageA.Id}", shopB.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Shop A's image is untouched.
        (await GalleryAsync(shopA.Token, productA.Id)).Single().ShouldSatisfyAllConditions(
            i => i.Id.ShouldBe(imageA.Id), i => i.IsPrimary.ShouldBeTrue());
        File.Exists(FileOf(imageA.Url)).ShouldBeTrue();
        await using var dbB = CreateContext(shopB.StoreId);
        (await dbB.ProductImages.CountAsync()).ShouldBe(0);
    }
}
