using System.Reflection;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    private readonly ITenantContext? _tenantContext;

    /// <param name="tenantContext">
    /// The current shop. Injected by DI on every request. Null only for design-time tools and model tests:
    /// then no shop is set and tenant-owned queries return nothing (fail-closed).
    /// </param>
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    /// <summary>Read by the tenant query filter on every query (EF Core re-evaluates it per query).</summary>
    private int? CurrentStoreId => _tenantContext?.StoreId;

    // Platform
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PendingRegistration> PendingRegistrations => Set<PendingRegistration>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();

    // Tenant-owned (StoreId)
    public DbSet<StoreMember> StoreMembers => Set<StoreMember>();
    public DbSet<StaffInvitation> StaffInvitations => Set<StaffInvitation>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<CustomerRegistration> CustomerRegistrations => Set<CustomerRegistration>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<DeliveryMethod> DeliveryMethods => Set<DeliveryMethod>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OrderComment> OrderComments => Set<OrderComment>();
    public DbSet<CustomerNote> CustomerNotes => Set<CustomerNote>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<StoreVisit> StoreVisits => Set<StoreVisit>();
    public DbSet<ProductView> ProductViews => Set<ProductView>();
    public DbSet<HomepageSection> HomepageSections => Set<HomepageSection>();
    public DbSet<HomepageSlide> HomepageSlides => Set<HomepageSlide>();
    public DbSet<HomepageImage> HomepageImages => Set<HomepageImage>();
    public DbSet<HomepageFeaturedProduct> HomepageFeaturedProducts => Set<HomepageFeaturedProduct>();

    public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken) =>
        // The Aspire Npgsql integration retries on transient errors: a manual transaction must run
        // inside the execution strategy. Any exception = rollback (the transaction is disposed uncommitted).
        Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });

    public bool InTransaction => Database.CurrentTransaction is not null;

    public Task AcquireCheckoutLockAsync(CancellationToken cancellationToken) =>
        AcquireShopLockAsync(ShopLock.Checkout, cancellationToken);

    public async Task AcquireShopLockAsync(ShopLock kind, CancellationToken cancellationToken)
    {
        var storeId = CurrentStoreId
                      ?? throw new InvalidOperationException("A shop lock needs the current shop.");

        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A shop lock must be taken inside a transaction.");
        }

        // Transaction-level advisory lock on (kind, shop): released automatically at commit or rollback.
        var lockClass = (int)kind;
        await Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockClass}, {storeId})", cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        ApplyTenantQueryFilters(builder);
    }

    /// <summary>
    /// Adds the named query filter "Tenant" (StoreId == current shop) to EVERY entity implementing
    /// <see cref="ITenantOwned"/>, so a new tenant-owned entity is protected automatically.
    /// </summary>
    private void ApplyTenantQueryFilters(ModelBuilder builder)
    {
        var applyFilter = typeof(ApplicationDbContext)
            .GetMethod(nameof(ApplyTenantQueryFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

        var tenantOwnedTypes = builder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && typeof(ITenantOwned).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var clrType in tenantOwnedTypes)
        {
            applyFilter.MakeGenericMethod(clrType).Invoke(this, [builder]);
        }
    }

    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantOwned
    {
        builder.Entity<TEntity>().HasQueryFilter(TenantQueryFilter.Name, e => e.StoreId == CurrentStoreId);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // Every amount is stored as numeric(18,3): TND has 1000 millimes (decision D14).
        configurationBuilder.Properties<decimal>()
            .HavePrecision(MoneyPrecision.Precision, MoneyPrecision.Scale);

        // Every domain enum is stored as readable text ("Pending", "Active"...) rather than a number.
        var enumTypes = typeof(StoreStatus).Assembly.GetTypes()
            .Where(t => t.IsEnum && t.Namespace == typeof(StoreStatus).Namespace);

        foreach (var enumType in enumTypes)
        {
            configurationBuilder.Properties(enumType)
                .HaveConversion<string>()
                .HaveMaxLength(32);
        }
    }
}
