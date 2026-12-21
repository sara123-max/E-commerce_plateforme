using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    // Platform
    DbSet<Store> Stores { get; }
    DbSet<Plan> Plans { get; }
    DbSet<Subscription> Subscriptions { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PendingRegistration> PendingRegistrations { get; }
    DbSet<PasswordResetCode> PasswordResetCodes { get; }
    DbSet<SystemLog> SystemLogs { get; }

    // Tenant-owned (StoreId)
    DbSet<StoreMember> StoreMembers { get; }
    DbSet<StaffInvitation> StaffInvitations { get; }
    DbSet<Customer> Customers { get; }
    DbSet<CustomerAddress> CustomerAddresses { get; }
    DbSet<CustomerRegistration> CustomerRegistrations { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductVariant> ProductVariants { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<StockMovement> StockMovements { get; }
    DbSet<DeliveryMethod> DeliveryMethods { get; }
    DbSet<Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderStatusHistory> OrderStatusHistory { get; }
    DbSet<Payment> Payments { get; }
    DbSet<OrderComment> OrderComments { get; }
    DbSet<CustomerNote> CustomerNotes { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<Coupon> Coupons { get; }
    DbSet<StoreVisit> StoreVisits { get; }
    DbSet<ProductView> ProductViews { get; }
    DbSet<HomepageSection> HomepageSections { get; }
    DbSet<HomepageSlide> HomepageSlides { get; }
    DbSet<HomepageImage> HomepageImages { get; }
    DbSet<HomepageFeaturedProduct> HomepageFeaturedProducts { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs <paramref name="operation"/> in ONE database transaction (all or nothing), compatible with the
    /// connection-retry strategy. Used when several aggregates must be created together (shop creation).
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken);

    /// <summary>True while a transaction of <see cref="ExecuteInTransactionAsync{T}"/> is open.</summary>
    bool InTransaction { get; }

    /// <summary>
    /// Inside <see cref="ExecuteInTransactionAsync{T}"/> only: makes the checkouts of the CURRENT shop run one after
    /// the other until the transaction ends (PostgreSQL advisory lock), so two customers cannot both take the last
    /// unit, and order numbers follow each other without gaps or duplicates. Other shops are not slowed down.
    /// </summary>
    Task AcquireCheckoutLockAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Inside <see cref="ExecuteInTransactionAsync{T}"/> only: makes the operations of one kind of the CURRENT shop
    /// run one after the other (PostgreSQL advisory lock, released at commit or rollback). Used for plan limits and
    /// subscription changes, so two simultaneous requests cannot both pass a check (Phase 6).
    /// </summary>
    Task AcquireShopLockAsync(ShopLock kind, CancellationToken cancellationToken);
}

/// <summary>Kinds of per-shop lock (first key of the PostgreSQL advisory lock; the second is the shop id).</summary>
public enum ShopLock
{
    Checkout = 1,

    /// <summary>Creating a product or a member: count then insert (plan limits, D37).</summary>
    Limits = 2,

    /// <summary>Requesting, renewing, cancelling or confirming a subscription (D41, D43).</summary>
    Subscription = 3,

    /// <summary>Publishing the home page or uploading a banner image (D55): one at a time per shop.</summary>
    Homepage = 4
}
