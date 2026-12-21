using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Azure.Identity;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Web.Infrastructure.Authorization;
using CleanArchitecture.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddWebServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddDatabaseDeveloperPageExceptionFilter();

        builder.Services.AddScoped<IUser, CurrentUser>();
        builder.Services.AddScoped<IClientInfo, ClientInfo>();

        builder.Services.AddHttpContextAccessor();

        builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        // Customise default API behaviour
        builder.Services.Configure<ApiBehaviorOptions>(options =>
            options.SuppressModelStateInvalidFilter = true);

        builder.Services.AddEndpointsApiExplorer();

        // Enums travel as readable text in JSON ("Email", "Sms", "Owner"...), not as numbers.
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Brute-force protection of the public authentication endpoints (per IP address).
        var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 20);
        // Page views of the storefront (D51): generous for a real visitor, blocks a script inflating the counters.
        var visitPermitLimit = builder.Configuration.GetValue("RateLimiting:VisitPermitLimit", 120);
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitingPolicies.Auth, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
            options.AddPolicy(RateLimitingPolicies.Visits, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = visitPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });

        builder.Services.AddOpenApi(options =>
        {
            options.AddOperationTransformer<ApiExceptionOperationTransformer>();
            // Adds the Bearer (JWT) scheme to the API documentation.
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
        });

        // CORS: only the configured frontend origins are allowed (no AllowAnyOrigin).
        // With no configured origins, every cross-origin request is refused.
        var allowedOrigins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];

        builder.Services.AddCors(options =>
            options.AddPolicy(CorsPolicies.Frontend, policy => policy
                .WithOrigins(allowedOrigins)
                .SetIsOriginAllowedToAllowWildcardSubdomains()
                .AllowAnyHeader()
                .AllowAnyMethod()
                // Needed for the HttpOnly refresh-token cookie (never with AllowAnyOrigin).
                .AllowCredentials()));

        // Authorization (CLAUDE.md §6.1): permission policies ("permission:products.write") checked against
        // the member's role loaded from the database for the current shop; SuperAdmin is a separate platform role.
        builder.Services.AddAuthorization(options =>
            options.AddPolicy(AuthorizationPolicies.SuperAdmin, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.SuperAdmin)));
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        // Platform permissions (D50): roles re-read from the database on every request.
        builder.Services.AddScoped<IAuthorizationHandler, PlatformPermissionAuthorizationHandler>();
        // 403 with an explanation and a code when the shop is suspended or read-only (D39, D40).
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ShopAccessAuthorizationResultHandler>();
    }

    public static void AddKeyVaultIfConfigured(this IHostApplicationBuilder builder)
    {
        var keyVaultUri = builder.Configuration["AZURE_KEY_VAULT_ENDPOINT"];
        if (!string.IsNullOrWhiteSpace(keyVaultUri))
        {
            builder.Configuration.AddAzureKeyVault(
                new Uri(keyVaultUri),
                new DefaultAzureCredential());
        }
    }
}
