namespace CleanArchitecture.Web.IntegrationTests.Auth;

/// <summary>A clock the tests can move (expired tokens, codes...).</summary>
public sealed class TestTimeProvider : TimeProvider
{
    public TestTimeProvider(DateTimeOffset now)
    {
        Now = now;
    }

    public DateTimeOffset Now { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;
}
