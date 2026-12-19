using System.Net;
using CleanArchitecture.Application.Features.Admin;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Subscriptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Helpers for the Phase 6 tests (SaaS management): plans written in the database (the tests start with an empty Plans
/// table), a Super Admin, subscription requests and offline payment confirmations through the real API.
/// </summary>
public abstract class SaasApiTestBase : OrderApiTestBase
{
    protected const string AdminEmail = "admin@tunishop.tn";

    private string? _adminToken;

    [SetUp]
    public void ForgetAdmin() => _adminToken = null;

    /// <summary>A Super Admin account (created once per test) and its access token.</summary>
    protected async Task<string> AdminTokenAsync()
    {
        if (_adminToken is null)
        {
            await CreatePlatformAdminAsync(AdminEmail);
            _adminToken = (await LoginSessionAsync(AdminEmail)).AccessToken;
        }

        return _adminToken;
    }

    /// <summary>A plan written directly in the database. Null limits = unlimited.</summary>
    protected static async Task<int> PlanAsync(
        string name, decimal monthly, decimal yearly, int? maxProducts, int? maxUsers, bool isActive = true, int sortOrder = 1)
    {
        await using var platform = CreateContext(storeId: null);
        var plan = Plan.Create(name, monthly, yearly, maxProducts, maxUsers, sortOrder);
        plan.SetActive(isActive);
        platform.Plans.Add(plan);
        await platform.SaveChangesAsync();
        return plan.Id;
    }

    protected static Task<int> StarterAsync() => PlanAsync("Starter", 110m, 1100m, 100, 2, sortOrder: 1);

    protected static Task<int> BusinessAsync() => PlanAsync("Business", 300m, 3000m, 1000, 10, sortOrder: 2);

    protected static Task<int> EnterpriseAsync() => PlanAsync("Enterprise", 400m, 4000m, null, null, sortOrder: 3);

    protected Task<HttpResponseMessage> RequestPlanAsync(string ownerToken, int planId, string billingPeriod = "Monthly") =>
        SendAsync(HttpMethod.Post, "/api/v1/subscriptions", ownerToken, new { planId, billingPeriod });

    protected async Task<CurrentSubscriptionDto> CurrentAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, "/api/v1/subscriptions/current", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ReadAsync<CurrentSubscriptionDto>(response);
    }

    protected Task<HttpResponseMessage> ConfirmAsync(int subscriptionId, string adminToken, decimal? amountPaid = null, string? note = null) =>
        SendAsync(HttpMethod.Post, $"/api/v1/admin/subscriptions/{subscriptionId}/confirm-payment", adminToken, new { amountPaid, note });

    /// <summary>The Owner requests <paramref name="planId"/>, the Super Admin confirms the payment. Returns the paid row.</summary>
    protected async Task<AdminSubscriptionDetailsDto> PayAsync(Merchant shop, int planId, string billingPeriod = "Monthly")
    {
        var request = await RequestPlanAsync(shop.Token, planId, billingPeriod);
        request.StatusCode.ShouldBe(HttpStatusCode.OK, await request.Content.ReadAsStringAsync());
        var pending = (await ReadAsync<CurrentSubscriptionDto>(request)).Pending.ShouldNotBeNull();

        var confirm = await ConfirmAsync(pending.Id, await AdminTokenAsync());
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK, await confirm.Content.ReadAsStringAsync());
        return await ReadAsync<AdminSubscriptionDetailsDto>(confirm);
    }

    /// <summary>One run of the hourly subscription task (D44), with the factory's clock.</summary>
    protected Task<int> RunSubscriptionTaskAsync() =>
        Factory.Services.GetRequiredService<SubscriptionLifecycleRunner>().RunOnceAsync(CancellationToken.None);

    /// <summary>The "code" extension of a 403 ProblemDetails (store_suspended / subscription_inactive).</summary>
    protected static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        var problem = await ReadAsync<ProblemDetails>(response);
        return problem.Extensions.TryGetValue("code", out var code) ? code?.ToString() : null;
    }

    protected static async Task<List<Subscription>> SubscriptionsOfAsync(int storeId)
    {
        await using var shop = CreateContext(storeId);
        return await shop.Subscriptions.OrderBy(s => s.Id).ToListAsync();
    }
}
