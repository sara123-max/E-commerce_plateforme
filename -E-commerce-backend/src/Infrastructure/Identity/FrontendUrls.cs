using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>Configuration section "App".</summary>
public sealed class AppUrlOptions
{
    public const string SectionName = "App";

    /// <summary>Base URL of the React app, e.g. "http://localhost:5173" in development.</summary>
    public string FrontendBaseUrl { get; set; } = string.Empty;
}

public sealed class FrontendUrls : IFrontendUrls
{
    private readonly AppUrlOptions _options;

    public FrontendUrls(IOptions<AppUrlOptions> options)
    {
        _options = options.Value;
    }

    public string PasswordReset(string userId, string token) =>
        $"{BaseUrl("password reset")}/reset-password"
        + $"?uid={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";

    public string StaffInvitation(string token) =>
        $"{BaseUrl("staff invitation")}/invitation#token={Uri.EscapeDataString(token)}";

    private string BaseUrl(string purpose) =>
        string.IsNullOrWhiteSpace(_options.FrontendBaseUrl)
            ? throw new InvalidOperationException($"App:FrontendBaseUrl is not configured: {purpose} links cannot be built.")
            : _options.FrontendBaseUrl.TrimEnd('/');
}
