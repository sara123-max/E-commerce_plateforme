using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// The refresh token travels ONLY in this cookie (CLAUDE.md §4.2): HttpOnly (unreadable by JavaScript, so an
/// XSS cannot steal it), Secure, SameSite=Strict (not sent by other sites), limited to /api/v1/auth.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "tunishop_refresh";
    public const string Path = "/api/v1/auth";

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
