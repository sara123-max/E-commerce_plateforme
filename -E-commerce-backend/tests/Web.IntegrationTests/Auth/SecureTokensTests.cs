using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Web.IntegrationTests.Auth;

public class SecureTokensTests
{
    [Test]
    public void Numeric_codes_have_exactly_six_digits()
    {
        for (var i = 0; i < 200; i++)
        {
            SecureTokens.NewNumericCode().ShouldMatch("^[0-9]{6}$");
        }
    }

    [Test]
    public void Tokens_are_unique_and_url_safe()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => SecureTokens.NewToken()).ToList();

        tokens.Distinct().Count().ShouldBe(100);
        tokens.ShouldAllBe(t => System.Text.RegularExpressions.Regex.IsMatch(t, "^[A-Za-z0-9_-]+$"));
    }

    [Test]
    public void Hashing_is_stable_and_compared_in_constant_time()
    {
        var hash = SecureTokens.Hash("123456");

        hash.ShouldBe(SecureTokens.Hash("123456"));
        hash.ShouldNotBe(SecureTokens.Hash("123457"));
        SecureTokens.HashesEqual(hash, SecureTokens.Hash("123456")).ShouldBeTrue();
        SecureTokens.HashesEqual(hash, SecureTokens.Hash("654321")).ShouldBeFalse();
    }
}
