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

    public string PasswordReset(string userId, string token)
    {
        if (string.IsNullOrWhiteSpace(_options.FrontendBaseUrl))
        {
            throw new InvalidOperationException("App:FrontendBaseUrl is not configured: password reset links cannot be built.");
        }

        return $"{_options.FrontendBaseUrl.TrimEnd('/')}/reset-password"
               + $"?uid={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";
    }
}
