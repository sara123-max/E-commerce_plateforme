using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CleanArchitecture.Web.IntegrationTests.Persistence;

/// <summary>
/// Builds the EF Core model in memory (no database connection) and checks the persistence rules:
/// money precision, enums stored as text, platform-level unique keys.
/// A mapping mistake (bad relationship, wrong key type...) makes these tests fail immediately.
/// </summary>
public class EfModelTests
{
    private static IModel BuildDesignTimeModel()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only_no_connection")
            .Options;

        using var context = new ApplicationDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [Test]
    public void Money_is_stored_with_three_decimals()
    {
        var model = BuildDesignTimeModel();

        foreach (var (entity, propertyName) in new[]
                 {
                     (typeof(Plan), nameof(Plan.MonthlyPrice)),
                     (typeof(Plan), nameof(Plan.YearlyPrice)),
                     (typeof(Subscription), nameof(Subscription.AmountPaid)),
                 })
        {
            var property = model.FindEntityType(entity)!.FindProperty(propertyName)!;
            property.GetPrecision().ShouldBe(18, $"{entity.Name}.{propertyName}");
            property.GetScale().ShouldBe(3, $"{entity.Name}.{propertyName}");
        }
    }

    [TestCase(typeof(Subscription), nameof(Subscription.Status))]
    [TestCase(typeof(Subscription), nameof(Subscription.BillingPeriod))] // nullable enum
    [TestCase(typeof(Store), nameof(Store.Status))]
    [TestCase(typeof(StoreMember), nameof(StoreMember.Role))]
    [TestCase(typeof(StoreMember), nameof(StoreMember.Status))]
    [TestCase(typeof(ApplicationUser), nameof(ApplicationUser.Kind))]
    [TestCase(typeof(DeliveryMethod), nameof(DeliveryMethod.Type))]
    public void Enums_are_stored_as_text(Type entity, string propertyName)
    {
        var property = BuildDesignTimeModel().FindEntityType(entity)!.FindProperty(propertyName)!;

        // HaveConversion<string>() sets the provider type; EF Core creates the actual converter at runtime.
        property.GetProviderClrType().ShouldBe(typeof(string), $"{entity.Name}.{propertyName}");
        property.GetMaxLength().ShouldBe(32, $"{entity.Name}.{propertyName}");
    }

    [Test]
    public void Subdomain_is_unique_across_the_platform()
    {
        var store = BuildDesignTimeModel().FindEntityType(typeof(Store))!;

        store.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Store.Subdomain) }))
            .IsUnique.ShouldBeTrue();
    }

    [Test]
    public void Refresh_tokens_are_looked_up_by_a_unique_hash()
    {
        var token = BuildDesignTimeModel().FindEntityType(typeof(RefreshToken))!;

        token.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(RefreshToken.TokenHash) }))
            .IsUnique.ShouldBeTrue();
    }

    private static IReadOnlyIndex IndexOn(IReadOnlyEntityType entity, params string[] properties) =>
        entity.GetIndexes().Single(i => i.Properties.Select(p => p.Name).SequenceEqual(properties));

    private static IReadOnlyIndex IndexNamed(IReadOnlyEntityType entity, string name) =>
        entity.GetIndexes().Single(i => i.Name == name);

    [Test]
    public void A_staff_account_appears_at_most_once_per_shop()
    {
        var member = BuildDesignTimeModel().FindEntityType(typeof(StoreMember))!;

        IndexOn(member, nameof(StoreMember.StoreId), nameof(StoreMember.UserId)).IsUnique.ShouldBeTrue();
    }

    [Test]
    public void A_shop_has_a_single_owner()
    {
        var member = BuildDesignTimeModel().FindEntityType(typeof(StoreMember))!;
        var index = IndexNamed(member, "IX_StoreMembers_StoreId_Owner");

        index.IsUnique.ShouldBeTrue();
        index.GetFilter().ShouldBe("\"Role\" = 'Owner'");
    }

    [TestCase(nameof(Customer.Email))]
    [TestCase(nameof(Customer.Phone))]
    [TestCase(nameof(Customer.UserId))]
    public void Customer_identifiers_are_unique_per_shop_only(string propertyName)
    {
        var customer = BuildDesignTimeModel().FindEntityType(typeof(Customer))!;

        IndexOn(customer, nameof(Customer.StoreId), propertyName).IsUnique.ShouldBeTrue();
        // No platform-wide unique index on the identifier alone (decision D13).
        customer.GetIndexes()
            .Where(i => i.Properties.Count == 1 && i.Properties[0].Name == propertyName)
            .ShouldAllBe(i => !i.IsUnique);
    }

    [TestCase("IX_CustomerRegistrations_StoreId_Email_Open", nameof(CustomerRegistration.Email))]
    [TestCase("IX_CustomerRegistrations_StoreId_Phone_Open", nameof(CustomerRegistration.Phone))]
    public void A_customer_sign_up_is_open_at_most_once_per_contact_and_shop(string indexName, string contact)
    {
        var registration = BuildDesignTimeModel().FindEntityType(typeof(CustomerRegistration))!;
        var index = IndexNamed(registration, indexName);

        index.Properties.Select(p => p.Name).ShouldBe(new[] { nameof(CustomerRegistration.StoreId), contact });
        index.IsUnique.ShouldBeTrue();
        index.GetFilter()!.ShouldContain("\"CompletedAt\" IS NULL");
    }

    [TestCase("IX_AspNetUsers_NormalizedEmail_NonCustomer")]
    [TestCase("IX_AspNetUsers_PhoneNumber_NonCustomer")]
    public void Staff_email_and_phone_are_unique_across_the_platform(string indexName)
    {
        var user = BuildDesignTimeModel().FindEntityType(typeof(ApplicationUser))!;
        var index = IndexNamed(user, indexName);

        index.IsUnique.ShouldBeTrue();
        index.GetFilter()!.ShouldContain("\"Kind\" <> 'Customer'");
    }

    [Test]
    public void An_address_belongs_to_a_customer_of_the_same_shop()
    {
        var address = BuildDesignTimeModel().FindEntityType(typeof(CustomerAddress))!;

        var foreignKey = address.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Customer));

        foreignKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(CustomerAddress.CustomerId), nameof(CustomerAddress.StoreId) });
        foreignKey.PrincipalKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(Customer.Id), nameof(Customer.StoreId) });
    }

    [Test]
    public void A_staff_comment_belongs_to_an_order_of_the_same_shop()
    {
        var comment = BuildDesignTimeModel().FindEntityType(typeof(OrderComment))!;

        var foreignKey = comment.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Order));

        foreignKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(OrderComment.OrderId), nameof(OrderComment.StoreId) });
        foreignKey.PrincipalKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(Order.Id), nameof(Order.StoreId) });
        comment.GetIndexes().ShouldContain(i => i.Properties.Select(p => p.Name).SequenceEqual(
            new[] { nameof(OrderComment.StoreId), nameof(OrderComment.OrderId), nameof(OrderComment.CreatedAt) }));
    }

    [Test]
    public void A_customer_note_belongs_to_a_customer_of_the_same_shop()
    {
        var note = BuildDesignTimeModel().FindEntityType(typeof(CustomerNote))!;

        var foreignKey = note.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Customer));

        foreignKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(CustomerNote.CustomerId), nameof(CustomerNote.StoreId) });
        foreignKey.PrincipalKey.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(Customer.Id), nameof(Customer.StoreId) });
        foreignKey.DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
    }

    [Test]
    public void A_notification_is_unique_per_shop_and_event_key()
    {
        var notification = BuildDesignTimeModel().FindEntityType(typeof(Notification))!;

        notification.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(
            new[] { nameof(Notification.StoreId), nameof(Notification.DedupeKey) }));
        notification.FindProperty(nameof(Notification.Channel))!.GetProviderClrType().ShouldBe(typeof(string));
        notification.FindProperty(nameof(Notification.Status))!.GetProviderClrType().ShouldBe(typeof(string));
    }

    [Test]
    public void A_coupon_code_is_unique_per_shop_and_its_type_stored_as_text()
    {
        var coupon = BuildDesignTimeModel().FindEntityType(typeof(Coupon))!;

        coupon.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(
            new[] { nameof(Coupon.StoreId), nameof(Coupon.Code) }));
        coupon.FindProperty(nameof(Coupon.Type))!.GetProviderClrType().ShouldBe(typeof(string));
        coupon.FindProperty(nameof(Coupon.Value))!.GetPrecision().ShouldBe(18);
    }

    [Test]
    public void A_staff_invitation_is_found_by_a_unique_hash_and_is_pending_once_per_contact_and_shop()
    {
        var invitation = BuildDesignTimeModel().FindEntityType(typeof(StaffInvitation))!;

        invitation.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(
            new[] { nameof(StaffInvitation.TokenHash) }));

        var pending = invitation.GetIndexes().Single(i => i.GetDatabaseName() == "IX_StaffInvitations_StoreId_Contact_Pending");
        pending.IsUnique.ShouldBeTrue();
        pending.Properties.Select(p => p.Name).ShouldBe(new[] { nameof(StaffInvitation.StoreId), nameof(StaffInvitation.Contact) });
        pending.GetFilter().ShouldBe("\"Status\" = 'Pending'");

        invitation.FindProperty(nameof(StaffInvitation.TokenHash))!.GetMaxLength().ShouldBe(64);
        invitation.FindProperty(nameof(StaffInvitation.Status))!.GetProviderClrType().ShouldBe(typeof(string));
        invitation.FindProperty(nameof(StaffInvitation.Role))!.GetProviderClrType().ShouldBe(typeof(string));
        invitation.FindProperty(nameof(StaffInvitation.Channel))!.GetProviderClrType().ShouldBe(typeof(string));
    }

    [TestCase("IX_Subscriptions_StoreId_OnePending", "\"Status\" = 'Pending'")]
    [TestCase("IX_Subscriptions_StoreId_OneTrial", "\"PlanId\" IS NULL")]
    public void A_shop_has_one_trial_and_one_pending_request_at_most(string indexName, string filter)
    {
        var subscription = BuildDesignTimeModel().FindEntityType(typeof(Subscription))!;

        var index = subscription.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
        index.IsUnique.ShouldBeTrue();
        index.Properties.Select(p => p.Name).ShouldBe(new[] { nameof(Subscription.StoreId) });
        index.GetFilter().ShouldBe(filter);
    }

    [Test]
    public void Subscriptions_keep_a_copy_of_the_plan_and_shops_their_suspension()
    {
        var model = BuildDesignTimeModel();
        var subscription = model.FindEntityType(typeof(Subscription))!;
        var store = model.FindEntityType(typeof(Store))!;

        subscription.FindProperty(nameof(Subscription.Price))!.GetPrecision().ShouldBe(18);
        subscription.FindProperty(nameof(Subscription.PlanName))!.GetMaxLength().ShouldBe(Plan.NameMaxLength);
        subscription.FindProperty(nameof(Subscription.MaxProducts))!.IsNullable.ShouldBeTrue(); // null = unlimited
        store.FindProperty(nameof(Store.SuspensionReason))!.GetMaxLength().ShouldBe(Store.SuspensionReasonMaxLength);
        // Computed in code, never stored.
        subscription.FindProperty("ProductLimit").ShouldBeNull();
        subscription.FindProperty("IsTrial").ShouldBeNull();
    }

    [Test]
    public void System_logs_have_no_foreign_key_and_are_indexed_for_the_filters()
    {
        var log = BuildDesignTimeModel().FindEntityType(typeof(SystemLog))!;

        // A log line must survive its shop: no foreign key, StoreId is plain data.
        log.GetForeignKeys().ShouldBeEmpty();
        log.FindProperty(nameof(SystemLog.StoreId))!.IsNullable.ShouldBeTrue();
        log.FindProperty(nameof(SystemLog.Message))!.GetMaxLength().ShouldBe(SystemLog.MessageMaxLength);

        log.GetIndexes().Select(i => string.Join(",", i.Properties.Select(p => p.Name))).ShouldBe(
            new[] { "Timestamp", "StoreId,Timestamp", "Severity,Timestamp" },
            ignoreOrder: true);
    }

    [Test]
    public void Visits_and_product_views_are_unique_per_visitor_and_day_and_belong_to_a_shop()
    {
        var model = BuildDesignTimeModel();
        var visit = model.FindEntityType(typeof(StoreVisit))!;
        var view = model.FindEntityType(typeof(ProductView))!;

        // The targets of the SQL upserts (VisitRecorder): any change here must change the SQL too.
        visit.GetIndexes().Single(i => i.IsUnique).Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(StoreVisit.StoreId), nameof(StoreVisit.Day), nameof(StoreVisit.VisitorId) });
        view.GetIndexes().Single(i => i.IsUnique).Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(ProductView.StoreId), nameof(ProductView.ProductId), nameof(ProductView.Day), nameof(ProductView.VisitorId) });

        // Tenant data (filtered by shop); a deleted product takes its views with it.
        typeof(CleanArchitecture.Domain.Common.ITenantOwned).IsAssignableFrom(typeof(StoreVisit)).ShouldBeTrue();
        typeof(CleanArchitecture.Domain.Common.ITenantOwned).IsAssignableFrom(typeof(ProductView)).ShouldBeTrue();
        view.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Product)).DeleteBehavior
            .ShouldBe(DeleteBehavior.Cascade);
        visit.GetTableName().ShouldBe("StoreVisits");
        view.GetTableName().ShouldBe("ProductViews");
    }

    [Test]
    public void Home_page_rows_point_only_to_rows_of_the_same_shop()
    {
        var model = BuildDesignTimeModel();
        var section = model.FindEntityType(typeof(HomepageSection))!;
        var slide = model.FindEntityType(typeof(HomepageSlide))!;
        var featured = model.FindEntityType(typeof(HomepageFeaturedProduct))!;

        // Each section once per shop, its type stored as text.
        section.GetIndexes().Single(i => i.IsUnique).Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(HomepageSection.StoreId), nameof(HomepageSection.Type) });
        section.FindProperty(nameof(HomepageSection.Type))!.GetProviderClrType().ShouldBe(typeof(string));

        // A slide uses 1 to 3 images of its own shop (collage), which cannot be deleted while used.
        var images = slide.GetForeignKeys().Where(fk => fk.PrincipalEntityType.ClrType == typeof(HomepageImage)).ToList();
        images.Select(fk => string.Join(",", fk.Properties.Select(p => p.Name))).ShouldBe(
            new[]
            {
                $"{nameof(HomepageSlide.ImageId)},{nameof(HomepageSlide.StoreId)}",
                $"{nameof(HomepageSlide.Image2Id)},{nameof(HomepageSlide.StoreId)}",
                $"{nameof(HomepageSlide.Image3Id)},{nameof(HomepageSlide.StoreId)}",
            },
            ignoreOrder: true);
        images.ShouldAllBe(fk => fk.DeleteBehavior == DeleteBehavior.Restrict);
        images.Single(fk => fk.Properties[0].Name == nameof(HomepageSlide.ImageId)).IsRequired.ShouldBeTrue();
        images.Single(fk => fk.Properties[0].Name == nameof(HomepageSlide.Image2Id)).IsRequired.ShouldBeFalse();

        // A featured product is a product of the same shop, picked once; deleting the product removes it.
        var product = featured.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Product));
        product.Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(HomepageFeaturedProduct.ProductId), nameof(HomepageFeaturedProduct.StoreId) });
        product.DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
        featured.GetIndexes().Single(i => i.IsUnique).Properties.Select(p => p.Name)
            .ShouldBe(new[] { nameof(HomepageFeaturedProduct.StoreId), nameof(HomepageFeaturedProduct.ProductId) });
    }
}
