using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// US-068 — proof on a real PostgreSQL database that shop A can neither read nor write shop B's data.
/// </summary>
public class TenantIsolationTests : PostgresTestBase
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private ShopData _shopA = null!;
    private ShopData _shopB = null!;

    [SetUp]
    public async Task CreateTwoShops()
    {
        _shopA = await CreateShopAsync("boutique-a");
        _shopB = await CreateShopAsync("boutique-b");
    }

    // 1. Reading
    [Test]
    public async Task Each_shop_reads_only_its_own_rows()
    {
        await using var context = CreateContext(_shopA.StoreId);

        (await context.StoreMembers.ToListAsync()).ShouldAllBe(m => m.StoreId == _shopA.StoreId);
        (await context.Customers.ToListAsync()).ShouldAllBe(c => c.StoreId == _shopA.StoreId);
        (await context.CustomerAddresses.ToListAsync()).ShouldAllBe(a => a.StoreId == _shopA.StoreId);
        (await context.Subscriptions.ToListAsync()).ShouldAllBe(s => s.StoreId == _shopA.StoreId);

        (await context.StoreMembers.CountAsync()).ShouldBe(1);
        (await context.Customers.CountAsync()).ShouldBe(1);
        (await context.CustomerAddresses.CountAsync()).ShouldBe(1);
        (await context.Subscriptions.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_row_of_another_shop_cannot_be_found_even_by_its_id()
    {
        await using var context = CreateContext(_shopA.StoreId);

        (await context.Customers.FindAsync(_shopB.CustomerId)).ShouldBeNull();
        (await context.Customers.FirstOrDefaultAsync(c => c.Id == _shopB.CustomerId)).ShouldBeNull();
        (await context.StoreMembers.AnyAsync(m => m.UserId == _shopB.OwnerUserId)).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_current_shop_no_tenant_row_is_visible()
    {
        await using var context = CreateContext(storeId: null);

        (await context.StoreMembers.CountAsync()).ShouldBe(0);
        (await context.Customers.CountAsync()).ShouldBe(0);
        (await context.CustomerAddresses.CountAsync()).ShouldBe(0);
        (await context.Subscriptions.CountAsync()).ShouldBe(0);

        // Platform tables are not tenant-owned and stay visible.
        (await context.Stores.CountAsync()).ShouldBe(2);
    }

    // 2. Writing
    [Test]
    public async Task A_row_of_another_shop_cannot_be_updated()
    {
        await using (var context = CreateContext(_shopA.StoreId))
        {
            // Simulates a bug that bypassed the read filter.
            var customerOfB = await context.Customers.IgnoreQueryFilters(TenantFilter)
                .SingleAsync(c => c.Id == _shopB.CustomerId);
            customerOfB.Block("tentative");

            await Should.ThrowAsync<TenantIsolationException>(() => context.SaveChangesAsync());
        }

        await using var shopB = CreateContext(_shopB.StoreId);
        (await shopB.Customers.SingleAsync()).IsBlocked.ShouldBeFalse();
    }

    [Test]
    public async Task A_row_of_another_shop_cannot_be_deleted()
    {
        await using (var context = CreateContext(_shopA.StoreId))
        {
            var memberOfB = await context.StoreMembers.IgnoreQueryFilters(TenantFilter)
                .SingleAsync(m => m.StoreId == _shopB.StoreId);
            context.StoreMembers.Remove(memberOfB);

            await Should.ThrowAsync<TenantIsolationException>(() => context.SaveChangesAsync());
        }

        await using var shopB = CreateContext(_shopB.StoreId);
        (await shopB.StoreMembers.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_new_row_is_stamped_with_the_current_shop_and_cannot_target_another()
    {
        await using var context = CreateContext(_shopA.StoreId);

        var stamped = StoreMember.Invite(_shopB.OwnerUserId, StoreRole.ProductManager, Now);
        context.StoreMembers.Add(stamped);
        await context.SaveChangesAsync();
        stamped.StoreId.ShouldBe(_shopA.StoreId);

        var forged = StoreMember.Invite(_shopA.CustomerUserId, StoreRole.OrderManager, Now);
        forged.StoreId = _shopB.StoreId;
        context.StoreMembers.Add(forged);

        await Should.ThrowAsync<TenantIsolationException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task The_shop_of_a_row_can_never_change()
    {
        await using var context = CreateContext(_shopA.StoreId);

        var member = await context.StoreMembers.SingleAsync();
        member.StoreId = _shopB.StoreId;

        await Should.ThrowAsync<TenantIsolationException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task Nothing_tenant_owned_can_be_written_without_a_current_shop()
    {
        await using var context = CreateContext(storeId: null);
        context.StoreMembers.Add(StoreMember.Invite(_shopA.OwnerUserId, StoreRole.Administrator, Now));

        await Should.ThrowAsync<TenantIsolationException>(() => context.SaveChangesAsync());
    }

    // 3. Database constraints (last line of defence, independent of the application code)
    [Test]
    public async Task The_same_customer_email_is_allowed_in_two_shops_but_not_twice_in_one()
    {
        await using (var platform = CreateContext(storeId: null))
        {
            (await platform.Customers.IgnoreQueryFilters(TenantFilter)
                .CountAsync(c => c.Email == "client@mail.tn")).ShouldBe(2);

            platform.Users.Add(NewUser("dup-user", "dup", "client@mail.tn", UserKind.Customer));
            await platform.SaveChangesAsync();
        }

        await using var context = CreateContext(_shopA.StoreId);
        context.Customers.Add(Customer.Create("dup-user", "Doublon", "client@mail.tn", null));

        var error = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task A_shop_cannot_have_two_owners()
    {
        await using var context = CreateContext(_shopA.StoreId);

        // StoreMember.Invite refuses the Owner role, so we force it to prove the DATABASE also refuses it.
        var secondOwner = StoreMember.Invite(_shopB.OwnerUserId, StoreRole.Administrator, Now);
        context.StoreMembers.Add(secondOwner);
        context.Entry(secondOwner).Property(m => m.Role).CurrentValue = StoreRole.Owner;

        var error = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task An_address_cannot_point_to_a_customer_of_another_shop()
    {
        await using var context = CreateContext(_shopA.StoreId);

        var address = CustomerAddress.Create("Pirate", "98000000", "1 rue X", "Sfax", "Sfax");
        context.CustomerAddresses.Add(address);
        context.Entry(address).Property(a => a.CustomerId).CurrentValue = _shopB.CustomerId;

        var error = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }
}
