using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>Seconds between two runs of the sending worker. 0 = no worker (the tests run it on demand).</summary>
    public int DispatchIntervalSeconds { get; set; } = 10;

    /// <summary>Messages sent per shop and per run.</summary>
    public int BatchSize { get; set; } = 50;
}

/// <summary>
/// One run of the outbox (D32): finds the shops with emails / SMS due, then sends each shop's messages in a scope
/// where that shop is the current tenant (normal tenant filter and save rules).
/// </summary>
public sealed class NotificationOutbox
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IOptions<NotificationOptions> _options;

    public NotificationOutbox(IServiceScopeFactory scopes, IOptions<NotificationOptions> options)
    {
        _scopes = scopes;
        _options = options;
    }

    /// <summary>Returns the number of messages handled (sent or failed).</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<int> shops;
        using (var scope = _scopes.CreateScope())
        {
            shops = await scope.ServiceProvider.GetRequiredService<NotificationDispatcher>().ShopsWithDueMessagesAsync(cancellationToken);
        }

        var handled = 0;
        foreach (var storeId in shops)
        {
            using var scope = _scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(storeId);
            handled += await scope.ServiceProvider.GetRequiredService<NotificationDispatcher>()
                .DispatchCurrentShopAsync(Math.Max(1, _options.Value.BatchSize), cancellationToken);
        }

        return handled;
    }
}

/// <summary>Background worker that runs the outbox every few seconds while the API is running.</summary>
public sealed class NotificationDispatchWorker : BackgroundService
{
    private readonly NotificationOutbox _outbox;
    private readonly IOptions<NotificationOptions> _options;
    private readonly ILogger<NotificationDispatchWorker> _logger;

    public NotificationDispatchWorker(
        NotificationOutbox outbox, IOptions<NotificationOptions> options, ILogger<NotificationDispatchWorker> logger)
    {
        _outbox = outbox;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.Value.DispatchIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _outbox.RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // The worker never stops the API: it logs and tries again at the next run.
                _logger.LogError(ex, "The notification outbox run failed.");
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
