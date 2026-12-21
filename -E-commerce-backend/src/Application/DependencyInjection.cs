using System.Reflection;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Application.Features.Catalogue.Stock;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Application.Features.Customers;
using CleanArchitecture.Application.Features.Dashboard;
using CleanArchitecture.Application.Features.Homepage;
using CleanArchitecture.Application.Features.Members;
using CleanArchitecture.Application.Features.Notifications;
using CleanArchitecture.Application.Features.Orders;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Application.Features.Subscriptions;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        builder.Services.AddMediatR(cfg => {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddOpenRequestPreProcessor(typeof(LoggingBehaviour<>));
            cfg.AddOpenBehavior(typeof(UnhandledExceptionBehaviour<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehaviour<,>));
        });

        builder.Services.AddScoped<VerificationCodeSender>();
        builder.Services.AddScoped<SessionIssuer>();
        builder.Services.AddScoped<AuditTrail>();
        builder.Services.AddScoped<StockLedger>();
        builder.Services.AddScoped<MerchantOrderReader>();
        builder.Services.AddScoped<MerchantCustomerReader>();
        builder.Services.AddScoped<OrderNotifier>();
        builder.Services.AddScoped<NotificationDispatcher>();
        builder.Services.AddScoped<OrderReceiptBuilder>();
        builder.Services.AddScoped<PlanLimits>();
        builder.Services.AddScoped<StaffInvitationSender>();
        builder.Services.AddScoped<SubscriptionNotifier>();
        builder.Services.AddScoped<SubscriptionLifecycle>();
        builder.Services.AddScoped<MerchantSubscriptionReader>();
        builder.Services.AddScoped<AdminStoreReader>();
        builder.Services.AddScoped<AdminSubscriptionReader>();
        builder.Services.AddScoped<DashboardReader>();
        builder.Services.AddScoped<CustomerSessionIssuer>();
        builder.Services.AddScoped<CurrentCustomer>();
        builder.Services.AddScoped<CustomerCodeSender>();
        builder.Services.AddScoped<HomepageImageStore>();
    }
}
