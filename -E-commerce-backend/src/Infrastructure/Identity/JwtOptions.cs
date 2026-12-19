using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>
/// Configuration section "Jwt". The signing key is a SECRET: user-secrets locally,
/// environment variable Jwt__SigningKey elsewhere. Never in appsettings.json.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "tunishop-api";
    public string Audience { get; set; } = "tunishop-app";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;

    public bool HasValidSigningKey => Encoding.UTF8.GetByteCount(SigningKey) >= MinimumKeyBytes;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
