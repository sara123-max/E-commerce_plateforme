namespace CleanArchitecture.Web.IntegrationTests.Security;

public class CorsTests
{
    private const string AllowOriginHeader = "Access-Control-Allow-Origin";

    private TestWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<HttpResponseMessage> SendPreflightAsync(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/Users/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");

        return await _client.SendAsync(request);
    }

    [Test]
    public async Task Preflight_from_the_configured_frontend_origin_is_allowed()
    {
        using var response = await SendPreflightAsync(TestWebApplicationFactory.AllowedOrigin);

        response.Headers.TryGetValues(AllowOriginHeader, out var values).ShouldBeTrue();
        values!.ShouldContain(TestWebApplicationFactory.AllowedOrigin);
    }

    [Test]
    public async Task Preflight_from_a_shop_subdomain_is_allowed()
    {
        const string shopOrigin = "http://fashion.localhost:5173";

        using var response = await SendPreflightAsync(shopOrigin);

        response.Headers.TryGetValues(AllowOriginHeader, out var values).ShouldBeTrue();
        values!.ShouldContain(shopOrigin);
    }

    [Test]
    public async Task Preflight_from_an_unknown_origin_is_refused()
    {
        using var response = await SendPreflightAsync("https://evil.example.com");

        response.Headers.Contains(AllowOriginHeader).ShouldBeFalse();
    }
}
