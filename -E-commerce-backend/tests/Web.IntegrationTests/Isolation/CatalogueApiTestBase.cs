using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CleanArchitecture.Application.Features.Catalogue.Categories;
using CleanArchitecture.Application.Features.Catalogue.Products;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>HTTP helpers for the catalogue API tests (Phase 3): real shops, real tokens, real PostgreSQL.</summary>
public abstract class CatalogueApiTestBase : AuthApiTestBase
{
    protected sealed record Merchant(string Token, int StoreId);

    /// <summary>Signs up a merchant (Owner of a new shop) through the API.</summary>
    protected async Task<Merchant> MerchantAsync(string subdomain)
    {
        var (session, _) = await RegisterMerchantAsync(subdomain, email: $"owner@{subdomain}.tn");
        return new Merchant(session.AccessToken, session.Store!.Id);
    }

    /// <summary>Access token of a new staff member with <paramref name="role"/> in the shop.</summary>
    protected async Task<string> StaffTokenAsync(int storeId, StoreRole role)
    {
        var email = $"{role.ToString().ToLowerInvariant()}-{storeId}@mail.tn";
        await CreateStaffMemberAsync(storeId, email, role);
        return (await LoginSessionAsync(email)).AccessToken;
    }

    protected async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        return await Client.SendAsync(request);
    }

    protected async Task<CategoryDto> CreateCategoryAsync(string token, string name, int? parentId = null)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/categories", token, new { name, parentId });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CategoryDto>(response);
    }

    protected async Task<ProductDetailsDto> CreateProductAsync(
        string token, string sku, string name = "Chemise en lin", decimal price = 89.900m, int initialStock = 0,
        int? categoryId = null, decimal? costPrice = null, string status = "Active", int lowStockThreshold = 5)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/products", token, new
        {
            name,
            sku,
            price,
            costPrice,
            initialStock,
            categoryId,
            status,
            lowStockThreshold,
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await ReadAsync<ProductDetailsDto>(response);
    }
}
