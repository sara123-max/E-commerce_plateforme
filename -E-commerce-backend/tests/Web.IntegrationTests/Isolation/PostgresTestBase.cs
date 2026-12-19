using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Data.Interceptors;
using CleanArchitecture.Infrastructure.Identity;
using CleanArchitecture.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Base class for tests against the real PostgreSQL test database:
/// applies the migrations once, empties every table before each test,
/// and creates DbContexts bound to a given shop with the production tenant interceptor.
/// </summary>
[NonParallelizable]
public abstract class PostgresTestBase
{
    protected static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private static bool _migrated;
    private static string _connectionString = string.Empty;

    /// <summary>Connection string of the PostgreSQL TEST database (available after the one-time setup).</summary>
    protected static string ConnectionString => _connectionString;

    // Empties every application table (keeps the migrations history). Test database only (see PostgresTestDatabase).
    private const string TruncateAllTables = """
        DO $$
        DECLARE r record;
        BEGIN
            FOR r IN SELECT tablename FROM pg_tables
                     WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
            LOOP
                EXECUTE 'TRUNCATE TABLE ' || quote_ident(r.tablename) || ' RESTART IDENTITY CASCADE';
            END LOOP;
        END $$;
        """;

    [OneTimeSetUp]
    public async Task ApplyMigrationsOnce()
    {
        _connectionString = PostgresTestDatabase.RequireConnectionString();

        if (!_migrated)
        {
            await using var context = CreateContext(storeId: null);
            await context.Database.MigrateAsync(); // creates tunishop_tests if needed; never deletes anything
            _migrated = true;
        }
    }

    [SetUp]
    public async Task EmptyTables()
    {
        await using var context = CreateContext(storeId: null);
        await context.Database.ExecuteSqlRawAsync(TruncateAllTables);
    }

    /// <summary>A context whose current shop is <paramref name="storeId"/> (null = platform, no shop).</summary>
    protected static ApplicationDbContext CreateContext(int? storeId)
    {
        var tenant = new TenantContext();
        if (storeId is not null)
        {
            tenant.SetStore(storeId.Value);
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_connectionString)
            .AddInterceptors(
                new TenantSaveChangesInterceptor(tenant),
                new AuditableEntityInterceptor(new TestUser(), TimeProvider.System))
            .Options;

        return new ApplicationDbContext(options, tenant);
    }

    protected sealed record ShopData(int StoreId, string Subdomain, string OwnerUserId, string CustomerUserId, int CustomerId);

    /// <summary>
    /// Creates a shop with its Owner, a trial subscription and one customer with a default address.
    /// Every shop's customer uses the SAME email (client@mail.tn): allowed, because customers are per shop (D13).
    /// </summary>
    protected static async Task<ShopData> CreateShopAsync(string subdomain)
    {
        var ownerUserId = Guid.NewGuid().ToString();
        var customerUserId = Guid.NewGuid().ToString();
        int storeId;

        await using (var platform = CreateContext(storeId: null))
        {
            var store = Store.Create($"Boutique {subdomain}", subdomain);
            platform.Stores.Add(store);
            platform.Users.Add(NewUser(ownerUserId, $"owner@{subdomain}.tn", $"owner@{subdomain}.tn", UserKind.Staff));
            platform.Users.Add(NewUser(customerUserId, $"{subdomain}:client@mail.tn", "client@mail.tn", UserKind.Customer));
            await platform.SaveChangesAsync();
            storeId = store.Id;
        }

        await using var shop = CreateContext(storeId);

        shop.StoreMembers.Add(StoreMember.CreateOwner(ownerUserId, Now));
        shop.Subscriptions.Add(Subscription.StartTrial(Now));

        var customer = Customer.Create(customerUserId, "Client Fidèle", "client@mail.tn", null);
        var address = CustomerAddress.Create("Client Fidèle", "98123456", "12 rue de Marseille", "Tunis", "Tunis");
        address.IsDefault = true;
        customer.Addresses.Add(address);
        shop.Customers.Add(customer);

        await shop.SaveChangesAsync();

        return new ShopData(storeId, subdomain, ownerUserId, customerUserId, customer.Id);
    }

    protected static ApplicationUser NewUser(string id, string userName, string email, UserKind kind) => new()
    {
        Id = id,
        UserName = userName,
        NormalizedUserName = userName.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        FullName = "Test",
        Kind = kind,
        SecurityStamp = Guid.NewGuid().ToString(),
    };

    private sealed class TestUser : IUser
    {
        public string? Id => "test-runner";
        public List<string>? Roles => null;
    }
}
