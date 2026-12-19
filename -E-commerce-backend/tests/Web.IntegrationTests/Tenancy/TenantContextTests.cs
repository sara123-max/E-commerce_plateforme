using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Tenancy;

namespace CleanArchitecture.Web.IntegrationTests.Tenancy;

public class TenantContextTests
{
    [Test]
    public void There_is_no_shop_by_default()
    {
        ITenantContext tenant = new TenantContext();

        tenant.StoreId.ShouldBeNull();
        tenant.HasStore.ShouldBeFalse();
        Should.Throw<TenantIsolationException>(() => tenant.RequiredStoreId);
    }

    [Test]
    public void The_shop_can_be_set_once()
    {
        ITenantContext tenant = new TenantContext();

        tenant.SetStore(5);
        tenant.SetStore(5); // same shop again: harmless

        tenant.RequiredStoreId.ShouldBe(5);
    }

    [Test]
    public void A_request_cannot_switch_to_another_shop()
    {
        var tenant = new TenantContext();
        tenant.SetStore(5);

        Should.Throw<TenantIsolationException>(() => tenant.SetStore(6));
        tenant.StoreId.ShouldBe(5);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void A_shop_id_must_be_positive(int storeId)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new TenantContext().SetStore(storeId));
    }
}
