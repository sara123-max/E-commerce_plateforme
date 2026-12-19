using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CleanArchitecture.Application.Features.CustomerAccount;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>HTTP helpers for the storefront and customer API tests (Phase 4): requests on a shop's own address.</summary>
public abstract class StorefrontApiTestBase : CatalogueApiTestBase
{
    protected const string CustomerCookieName = "tunishop_customer_refresh";

    /// <summary>A request on a shop's own address ("fashion.localhost").</summary>
    protected async Task<HttpResponseMessage> ShopAsync(
        HttpMethod method, string subdomain, string path, object? body = null, string? token = null, string? cookie = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1/storefront{path}");
        request.Headers.Host = $"{subdomain}.localhost";
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"{CustomerCookieName}={cookie}");
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        return await Client.SendAsync(request);
    }

    protected static string? CustomerSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(CustomerCookieName + "=", StringComparison.Ordinal))
            : null;

    protected static string CustomerTokenFrom(HttpResponseMessage response)
    {
        var header = CustomerSetCookie(response) ?? throw new InvalidOperationException("No customer refresh cookie was set.");
        return header.Split(';')[0][(CustomerCookieName.Length + 1)..];
    }

    protected Task<HttpResponseMessage> StartSignUpAsync(string subdomain, string? email = null, string? phone = null) =>
        ShopAsync(HttpMethod.Post, subdomain, "/auth/register", new
        {
            fullName = "Sami Trabelsi",
            email,
            phone,
            password = DefaultPassword,
            confirmPassword = DefaultPassword,
        });

    /// <summary>Sign-up steps 1 and 2 on a shop: returns the session and the customer refresh token.</summary>
    protected async Task<(CustomerSessionDto Session, string RefreshToken)> SignUpAsync(
        string subdomain, string? email = null, string? phone = null)
    {
        var start = await StartSignUpAsync(subdomain, email, phone);
        start.StatusCode.ShouldBe(HttpStatusCode.OK, await start.Content.ReadAsStringAsync());
        var started = await ReadAsync<CustomerSignUpStartedDto>(start);

        var destination = Factory.Messages.Messages.Last().To;
        var verify = await ShopAsync(HttpMethod.Post, subdomain, "/auth/verify",
            new { registrationId = started.RegistrationId, code = Factory.Messages.LastCodeFor(destination) });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK, await verify.Content.ReadAsStringAsync());

        return (await ReadAsync<CustomerSessionDto>(verify), CustomerTokenFrom(verify));
    }

    protected Task<HttpResponseMessage> CustomerLoginAsync(string subdomain, string identifier, string password = DefaultPassword) =>
        ShopAsync(HttpMethod.Post, subdomain, "/auth/login", new { identifier, password });
}
