using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CleanArchitecture.Web.IntegrationTests.Auth;

public class AccessTokenServiceTests
{
    private static readonly JwtOptions Settings = new()
    {
        SigningKey = TestWebApplicationFactory.JwtSigningKey,
        AccessTokenMinutes = 15,
    };

    private static JwtAccessTokenService Service(TimeProvider time) =>
        new(Options.Create(Settings), time);

    private static TokenValidationParameters Parameters(JwtOptions options) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Audience,
        IssuerSigningKey = options.CreateSigningKey(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero,
    };

    [Test]
    public async Task A_token_carries_the_user_the_shop_and_platform_roles_and_lasts_15_minutes()
    {
        var before = DateTimeOffset.UtcNow;
        var token = Service(TimeProvider.System).Create("user-1", storeId: 7, [Roles.SuperAdmin]);

        token.ExpiresAt.ShouldBeInRange(before.AddMinutes(15).AddSeconds(-5), before.AddMinutes(15).AddSeconds(5));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, Parameters(Settings));

        result.IsValid.ShouldBeTrue(result.Exception?.Message);
        result.Claims[JwtRegisteredClaimNames.Sub].ShouldBe("user-1");
        result.Claims[TenantClaimTypes.StoreId].ShouldBe("7");
        result.Claims[JwtAccessTokenService.RoleClaim].ShouldBe(Roles.SuperAdmin);
    }

    [Test]
    public async Task A_platform_token_has_no_shop()
    {
        var token = Service(TimeProvider.System).Create("admin-1", storeId: null, []);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, Parameters(Settings));

        result.IsValid.ShouldBeTrue();
        result.Claims.ContainsKey(TenantClaimTypes.StoreId).ShouldBeFalse();
    }

    [Test]
    public async Task An_expired_token_is_rejected()
    {
        var oneHourAgo = new TestTimeProvider(DateTimeOffset.UtcNow.AddHours(-1));
        var token = Service(oneHourAgo).Create("user-1", 7, []);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, Parameters(Settings));

        result.IsValid.ShouldBeFalse();
        result.Exception.ShouldBeOfType<SecurityTokenExpiredException>();
    }

    [Test]
    public async Task A_token_signed_with_another_key_is_rejected()
    {
        var forged = new JwtAccessTokenService(
            Options.Create(new JwtOptions { SigningKey = "another-key-of-an-attacker-0123456789-abcdefgh" }),
            TimeProvider.System).Create("user-1", 7, []);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(forged.Token, Parameters(Settings));

        result.IsValid.ShouldBeFalse();
    }
}
