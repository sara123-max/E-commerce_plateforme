using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Features.Notifications;

/// <summary>
/// Sends the pending emails / SMS of the outbox (D32). Run by the background worker, never by a merchant request:
/// <see cref="ShopsWithDueMessagesAsync"/> lists the shops that have something to send (the only platform-level
/// read, ids only); then each shop is processed in its own scope with that shop as the current tenant, so every
/// other read and write goes through the normal tenant filter and save rules.
/// A message is claimed before it is sent (conditional update), so two workers never send the same message.
/// If the process stops between "sent" and "saved", the message is sent again after its lease: at-least-once.
/// </summary>
public sealed class NotificationDispatcher
{
    /// <summary>How long a claimed message is reserved for the worker that claimed it.</summary>
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;
    private readonly TimeProvider _time;
    private readonly ILogger<NotificationDispatcher> _logger;

    public NotificationDispatcher(
        IApplicationDbContext context, IEmailSender email, ISmsSender sms, TimeProvider time, ILogger<NotificationDispatcher> logger)
    {
        _context = context;
        _email = email;
        _sms = sms;
        _time = time;
        _logger = logger;
    }

    /// <summary>Shops with at least one email / SMS due now (ids only; nothing else is read across shops).</summary>
    public async Task<IReadOnlyList<int>> ShopsWithDueMessagesAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        return await _context.Notifications
            .IgnoreQueryFilters(TenantFilter)
            .Where(n => n.Status == NotificationStatus.Pending && n.NextAttemptAt <= now)
            .Select(n => n.StoreId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Sends up to <paramref name="batchSize"/> due messages of the CURRENT shop. Returns how many were handled.</summary>
    public async Task<int> DispatchCurrentShopAsync(int batchSize, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();

        // Tenant-filtered: the current shop's messages only.
        var due = await _context.Notifications.AsNoTracking()
            .Where(n => n.Status == NotificationStatus.Pending && n.NextAttemptAt <= now)
            .OrderBy(n => n.NextAttemptAt).ThenBy(n => n.Id)
            .Select(n => new { n.Id, n.NextAttemptAt })
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var handled = 0;
        foreach (var candidate in due)
        {
            // Claim: only one worker wins this update; the others see 0 rows and skip the message.
            var leaseUntil = now + Lease;
            var claimed = await _context.Notifications
                .Where(n => n.Id == candidate.Id && n.Status == NotificationStatus.Pending && n.NextAttemptAt == candidate.NextAttemptAt)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.NextAttemptAt, leaseUntil), cancellationToken);
            if (claimed == 0)
            {
                continue;
            }

            var notification = await _context.Notifications.FirstAsync(n => n.Id == candidate.Id, cancellationToken);
            try
            {
                if (notification.Channel == NotificationChannel.Email)
                {
                    await _email.SendAsync(notification.Destination!, notification.Title, notification.Body, cancellationToken);
                }
                else
                {
                    await _sms.SendAsync(notification.Destination!, notification.Body, cancellationToken);
                }

                notification.MarkSent(_time.GetUtcNow());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // No message content and no address in the log: only the id, the channel and the error type.
                _logger.LogWarning(
                    "Notification {NotificationId} ({Channel}) not sent, attempt {Attempt}: {Error}",
                    notification.Id, notification.Channel, notification.Attempts + 1, ex.GetType().Name);
                notification.RecordFailure($"{ex.GetType().Name}: {ex.Message}", _time.GetUtcNow());
            }

            await _context.SaveChangesAsync(cancellationToken);
            handled++;
        }

        return handled;
    }
}
