using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Tenancy;

/// <summary>
/// Read-side isolation: every tenant-owned entity gets the "Tenant" query filter automatically.
/// Checked on the generated SQL (no database needed); proven on real data in step 6.
/// </summary>
public class TenantQueryFilterTests
{
    private static ApplicationDbContext NewContext()
    {
        var tenant = new TenantContext();
        tenant.SetStore(5);

        return new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql("Host=localhost;Database=sql_generation_only_no_connection")
                .Options,
            tenant);
    }

    private static string SqlFor(ApplicationDbContext context, Type entityType)
    {
        var set = typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!
            .MakeGenericMethod(entityType)
            .Invoke(context, null)!;

        return ((IQueryable)set).ToQueryString();
    }

    [Test]
    public void Every_tenant_owned_entity_is_filtered_by_shop()
    {
        using var context = NewContext();

        var tenantOwned = context.Model.GetEntityTypes()
            .Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .ToList();

        tenantOwned.ShouldContain(typeof(StoreMember));
        tenantOwned.ShouldContain(typeof(Customer));
        tenantOwned.ShouldContain(typeof(CustomerAddress));
        tenantOwned.ShouldContain(typeof(Subscription));

        foreach (var type in tenantOwned)
        {
            SqlFor(context, type).ShouldContain("\"StoreId\" = @", customMessage: type.Name);
        }
    }

    [TestCase(typeof(Store))]
    [TestCase(typeof(Plan))]
    public void Platform_entities_are_not_filtered(Type entityType)
    {
        using var context = NewContext();

        SqlFor(context, entityType).ShouldNotContain("WHERE");
    }
}
