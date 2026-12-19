using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// The CUSTOMER refresh token (storefront). Same protections as the merchant cookie (HttpOnly, Secure,
/// SameSite=Strict), but its own name and path, and set on the shop's own address ("fashion.localhost"): the
/// browser keeps one cookie per shop and never sends it to the dashboard, nor the dashboard's cookie here.
/// </summary>
public static class CustomerRefreshTokenCookie
{
    public const string Name = "tunishop_customer_refresh";
    public const string Path = "/api/v1/storefront/auth";

    public static void Write(HttpResponse response, IssuedRefreshToken token) =>
        response.Cookies.Append(Name, token.Token, Options(token.ExpiresAt));

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) ? value : null;

    public static void Delete(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(expires: null));

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
        IsEssential = true,
    };
}
