using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Subscriptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Subscriptions;

public sealed class SubscriptionLifecycleOptions
{
    public const string SectionName = "Subscriptions";

    /// <summary>Minutes between two runs of the subscription task (D44). 0 = no worker (the tests run it on demand).</summary>
    public int CheckIntervalMinutes { get; set; } = 60;
}

/// <summary>
/// One run of the subscription task (D44): finds the shops whose trial or paid period is ending or ended, then processes
/// each shop in a scope where that shop is the current tenant (normal tenant filter and save rules).
/// </summary>
public sealed class SubscriptionLifecycleRunner
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<SubscriptionLifecycleRunner> _logger;

    public SubscriptionLifecycleRunner(IServiceScopeFactory scopes, ILogger<SubscriptionLifecycleRunner> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    /// <summary>Returns the number of changes (periods closed + reminders added).</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<int> shops;
        using (var scope = _scopes.CreateScope())
        {
            shops = await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycle>().ShopsToCheckAsync(cancellationToken);
        }

        var changes = 0;
        foreach (var storeId in shops)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
                changes += await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycle>().ProcessCurrentShopAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One shop's problem never stops the others; it is tried again at the next run.
                _logger.LogError(ex, "The subscription task failed for shop {StoreId}.", storeId);
            }
        }

        return changes;
    }
}

/// <summary>Background worker that runs the subscription task every hour while the API is running (D44).</summary>
public sealed class SubscriptionLifecycleWorker : BackgroundService
{
    private readonly SubscriptionLifecycleRunner _runner;
    private readonly IOptions<SubscriptionLifecycleOptions> _options;
    private readonly ILogger<SubscriptionLifecycleWorker> _logger;

    public SubscriptionLifecycleWorker(
        SubscriptionLifecycleRunner runner, IOptions<SubscriptionLifecycleOptions> options, ILogger<SubscriptionLifecycleWorker> logger)
    {
        _runner = runner;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.Value.CheckIntervalMinutes));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _runner.RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The subscription task run failed.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
