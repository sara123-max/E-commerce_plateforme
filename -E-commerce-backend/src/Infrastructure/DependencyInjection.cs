using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure.Analytics;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Data.Interceptors;
using CleanArchitecture.Infrastructure.Documents;
using CleanArchitecture.Infrastructure.Identity;
using CleanArchitecture.Infrastructure.Media;
using CleanArchitecture.Infrastructure.Messaging;
using CleanArchitecture.Infrastructure.Monitoring;
using CleanArchitecture.Infrastructure.Notifications;
using CleanArchitecture.Infrastructure.Subscriptions;
using CleanArchitecture.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IHostApplicationBuilder builder)
    {
        // The connection string is never stored in appsettings.json.
        // Local development: .NET User Secrets. Other environments: environment variable
        // ConnectionStrings__E-commerceDB (or the value injected by the Aspire AppHost).
        var connectionString = builder.Configuration.GetConnectionString(Services.Database);
        Guard.Against.NullOrWhiteSpace(connectionString, message:
            $"Connection string '{Services.Database}' not found. For local development run: " +
            $"dotnet user-secrets set \"ConnectionStrings:{Services.Database}\" \"<connection string>\" --project src/Web");

        // Multi-tenancy (CLAUDE.md §5): the current shop of the request, its resolution,
        // and the save-time guard. The tenant guard is registered first so it runs before auditing.
        builder.Services.Configure<TenancyOptions>(builder.Configuration.GetSection(TenancyOptions.SectionName));
        builder.Services.AddScoped<ITenantContext, TenantContext>();
        builder.Services.AddScoped<ICurrentMembership, CurrentMembership>();
        builder.Services.AddScoped<TenantResolver>();
        builder.Services.AddScoped<ISaveChangesInterceptor, TenantSaveChangesInterceptor>();

        builder.Services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();
        // Automatic audit of changes and deletions, and read-only audit rows (US-065, US-066, D49).
        builder.Services.AddScoped<ISaveChangesInterceptor, AuditChangesInterceptor>();

        builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            options.UseNpgsql(connectionString);
        });

        builder.EnrichNpgsqlDbContext<ApplicationDbContext>();

        builder.Services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());

        builder.Services.AddScoped<ApplicationDbContextInitialiser>();

        // Authentication (Phase 2, CLAUDE.md §7): JWT access tokens (~15 min) + rotating refresh tokens.
        // The template's cookie login and its ready-made Identity endpoints (MapIdentityApi) are removed:
        // they created active accounts without verification and without a shop.
        var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
        var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();

        if (!jwtOptions.HasValidSigningKey)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is missing or shorter than 32 bytes. For local development, generate one with "
                + "the PowerShell commands in docs/getting-started.md (dotnet user-secrets set \"Jwt:SigningKey\" ...).");
        }

        builder.Services.Configure<JwtOptions>(jwtSection);

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwtOptions.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        builder.Services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Customers reuse the same email in several shops (D13): uniqueness is enforced
                // by our own indexes, and their UserName contains ':' ("<storeId>:<email or phone>").
                options.User.RequireUniqueEmail = false;
                options.User.AllowedUserNameCharacters =
                    "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+:";
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddErrorDescriber<FrenchIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        // Password reset links expire after 1 hour.
        builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

        builder.Services.AddSingleton<IAccessTokenService, JwtAccessTokenService>();
        builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        builder.Services.AddScoped<IPasswordService, PasswordService>();
        builder.Services.AddScoped<IUserAccounts, UserAccounts>();
        builder.Services.AddSingleton<ICodeHasher, HmacCodeHasher>();
        builder.Services.Configure<AppUrlOptions>(builder.Configuration.GetSection(AppUrlOptions.SectionName));
        builder.Services.AddSingleton<IFrontendUrls, FrontendUrls>();

        // Email / SMS: providers are chosen before production (CLAUDE.md §11). Development prints the
        // message to the console marked "NOT SENT"; every other environment refuses (HTTP 503).
        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
            builder.Services.AddSingleton<ISmsSender, DevelopmentSmsSender>();
        }
        else
        {
            builder.Services.AddSingleton<IEmailSender, UnavailableEmailSender>();
            builder.Services.AddSingleton<ISmsSender, UnavailableSmsSender>();
        }

        // Notification outbox (D32): emails / SMS are saved with the change they announce, then sent by a background
        // worker with retries. DispatchIntervalSeconds = 0 disables the worker (the tests run the outbox on demand).
        builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection(NotificationOptions.SectionName));
        builder.Services.AddSingleton<NotificationOutbox>();

        // "Bon de commande" PDF of an order (D31), QuestPDF Community license.
        builder.Services.AddSingleton<IOrderReceiptRenderer, QuestPdfOrderReceiptRenderer>();
        if (builder.Configuration.GetValue<int?>($"{NotificationOptions.SectionName}:{nameof(NotificationOptions.DispatchIntervalSeconds)}") is not <= 0)
        {
            builder.Services.AddHostedService<NotificationDispatchWorker>();
        }

        // Subscription task (D44): closes ended periods and sends the reminders every hour.
        // CheckIntervalMinutes = 0 disables the worker (the tests run it on demand).
        builder.Services.Configure<SubscriptionLifecycleOptions>(builder.Configuration.GetSection(SubscriptionLifecycleOptions.SectionName));
        builder.Services.AddSingleton<SubscriptionLifecycleRunner>();
        if (builder.Configuration.GetValue<int?>(
                $"{SubscriptionLifecycleOptions.SectionName}:{nameof(SubscriptionLifecycleOptions.CheckIntervalMinutes)}") is not <= 0)
        {
            builder.Services.AddHostedService<SubscriptionLifecycleWorker>();
        }

        // Storefront visits and product views (D51): one SQL upsert per page view.
        builder.Services.AddScoped<IVisitRecorder, VisitRecorder>();

        // Monitoring (US-062, D47): real measures only, and request counters kept in memory since the start.
        builder.Services.AddSingleton<IRequestCounter, RequestCounter>();
        builder.Services.AddScoped<IPlatformMetrics, PlatformMetrics>();

        // System logs (US-063, D48): Warning and above also go to the SystemLogs table, cleaned of secrets, kept 30 days.
        // FlushIntervalSeconds = 0 disables the worker (the tests write the lines on demand).
        builder.Services.Configure<SystemLogOptions>(builder.Configuration.GetSection(SystemLogOptions.SectionName));
        builder.Services.AddSingleton<SystemLogQueue>();
        builder.Services.AddSingleton<SystemLogWriter>();
        builder.Services.AddSingleton<ILoggerProvider, SystemLogLoggerProvider>();
        if (builder.Configuration.GetValue<int?>($"{SystemLogOptions.SectionName}:{nameof(SystemLogOptions.FlushIntervalSeconds)}") is not <= 0)
        {
            builder.Services.AddHostedService<SystemLogWorker>();
        }

        // Product images (D20): files in a local folder served under /media, prepared with SkiaSharp.
        builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
        builder.Services.AddSingleton<LocalFileStorage>();
        builder.Services.AddSingleton<IFileStorage>(provider => provider.GetRequiredService<LocalFileStorage>());
        builder.Services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddTransient<IIdentityService, IdentityService>();
    }
}
