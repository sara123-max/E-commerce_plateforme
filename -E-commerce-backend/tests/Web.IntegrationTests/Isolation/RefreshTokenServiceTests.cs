using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Identity;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Web.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>Refresh tokens against PostgreSQL: hash-only storage, rotation, reuse detection, logout, expiry.</summary>
public class RefreshTokenServiceTests : PostgresTestBase
{
    private const string UserId = "session-user";

    [SetUp]
    public async Task CreateUser()
    {
        await using var platform = CreateContext(storeId: null);
        platform.Users.Add(NewUser(UserId, "session@tunishop.tn", "session@tunishop.tn", UserKind.Staff));
        await platform.SaveChangesAsync();
    }

    private static RefreshTokenService Service(ApplicationDbContext context, TimeProvider? time = null) =>
        new(context, Options.Create(new JwtOptions { SigningKey = TestWebApplicationFactory.JwtSigningKey, RefreshTokenDays = 14 }),
            time ?? TimeProvider.System);

    [Test]
    public async Task Only_a_hash_of_the_token_is_stored()
    {
        await using var context = CreateContext(storeId: null);

        var issued = await Service(context).IssueAsync(UserId, storeId: null, "127.0.0.1", CancellationToken.None);

        var stored = await context.RefreshTokens.SingleAsync();
        stored.TokenHash.ShouldBe(SecureTokens.Hash(issued.Token));
        stored.TokenHash.ShouldNotContain(issued.Token);
        issued.Token.Length.ShouldBeGreaterThanOrEqualTo(43); // 256 bits, base64url
    }

    [Test]
    public async Task A_token_is_rotated_on_use_and_the_old_one_is_closed()
    {
        await using var context = CreateContext(storeId: null);
        var service = Service(context);
        var first = await service.IssueAsync(UserId, null, null, CancellationToken.None);

        var rotation = await service.RotateAsync(first.Token, null, CancellationToken.None);

        rotation.Succeeded.ShouldBeTrue();
        rotation.UserId.ShouldBe(UserId);
        rotation.NewToken!.Token.ShouldNotBe(first.Token);

        await using var check = CreateContext(storeId: null);
        var old = await check.RefreshTokens.SingleAsync(t => t.TokenHash == SecureTokens.Hash(first.Token));
        old.RevokedAt.ShouldNotBeNull();
        old.ReplacedByTokenHash.ShouldBe(SecureTokens.Hash(rotation.NewToken.Token));
    }

    [Test]
    public async Task Reusing_a_rotated_token_closes_every_session()
    {
        await using var context = CreateContext(storeId: null);
        var service = Service(context);
        var first = await service.IssueAsync(UserId, null, null, CancellationToken.None);
        var second = (await service.RotateAsync(first.Token, null, CancellationToken.None)).NewToken!;

        var replay = await service.RotateAsync(first.Token, null, CancellationToken.None);

        replay.Failure.ShouldBe(RefreshFailure.Reused);
        (await service.RotateAsync(second.Token, null, CancellationToken.None)).Failure.ShouldBe(RefreshFailure.Invalid);

        await using var check = CreateContext(storeId: null);
        (await check.RefreshTokens.CountAsync(t => t.UserId == UserId && t.RevokedAt == null)).ShouldBe(0);
    }

    [Test]
    public async Task A_logged_out_token_cannot_be_used()
    {
        await using var context = CreateContext(storeId: null);
        var service = Service(context);
        var issued = await service.IssueAsync(UserId, null, null, CancellationToken.None);

        await service.RevokeAsync(issued.Token, "logout", CancellationToken.None);

        (await service.RotateAsync(issued.Token, null, CancellationToken.None)).Failure.ShouldBe(RefreshFailure.Invalid);
    }

    [Test]
    public async Task An_expired_token_cannot_be_used()
    {
        await using var context = CreateContext(storeId: null);
        var issued = await Service(context, new TestTimeProvider(DateTimeOffset.UtcNow.AddDays(-15)))
            .IssueAsync(UserId, null, null, CancellationToken.None);

        var rotation = await Service(context).RotateAsync(issued.Token, null, CancellationToken.None);

        rotation.Failure.ShouldBe(RefreshFailure.Expired);
    }

    [TestCase("")]
    [TestCase("not-a-real-token")]
    public async Task An_unknown_token_is_invalid(string token)
    {
        await using var context = CreateContext(storeId: null);

        (await Service(context).RotateAsync(token, null, CancellationToken.None)).Failure.ShouldBe(RefreshFailure.Invalid);
    }

    [Test]
    public async Task Revoking_all_sessions_closes_every_active_token()
    {
        await using var context = CreateContext(storeId: null);
        var service = Service(context);
        await service.IssueAsync(UserId, null, null, CancellationToken.None);
        await service.IssueAsync(UserId, null, null, CancellationToken.None);

        await service.RevokeAllForUserAsync(UserId, "password-reset", CancellationToken.None);

        await using var check = CreateContext(storeId: null);
        (await check.RefreshTokens.CountAsync(t => t.UserId == UserId && t.RevokedAt == null)).ShouldBe(0);
    }
}
