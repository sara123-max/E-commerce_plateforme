using CleanArchitecture.Infrastructure.Tenancy;

namespace CleanArchitecture.Web.IntegrationTests.Tenancy;

public class SubdomainParserTests
{
    private static readonly string[] RootDomains = ["localhost", "tunishop.com"];

    [TestCase("fashion.localhost", "fashion")]
    [TestCase("Fashion.TuniShop.com", "fashion")]
    [TestCase("ma-boutique.tunishop.com.", "ma-boutique")]
    public void A_shop_subdomain_is_extracted(string host, string expected)
    {
        SubdomainParser.GetShopSubdomain(host, RootDomains).ShouldBe(expected);
    }

    [TestCase("localhost")]               // the platform itself
    [TestCase("tunishop.com")]
    [TestCase("www.tunishop.com")]        // reserved
    [TestCase("admin.localhost")]         // reserved
    [TestCase("a.b.tunishop.com")]        // deeper name
    [TestCase("fashion.evil.com")]        // foreign domain
    [TestCase("eviltunishop.com")]        // not a real subdomain of tunishop.com
    [TestCase("my_shop.localhost")]       // invalid characters
    [TestCase("")]
    [TestCase(null)]
    public void Other_hosts_are_not_shops(string? host)
    {
        SubdomainParser.GetShopSubdomain(host, RootDomains).ShouldBeNull();
    }

    [Test]
    public void No_root_domain_configured_means_no_shop()
    {
        SubdomainParser.GetShopSubdomain("fashion.localhost", []).ShouldBeNull();
    }
}
