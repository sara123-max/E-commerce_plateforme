using System.Linq.Expressions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// One period (or one request) of a shop's subscription. Tenant-owned: a merchant only sees their own shop's rows.
/// The rows are the history (never deleted). Phase 6 rules (D2, D41–D46):
/// - the free trial (no plan): created once with the shop, 14 days, trial limits (<see cref="TrialPolicy"/>);
/// - a request (<see cref="SubscriptionStatus.Pending"/>): a NEW row with a copy of the plan's name, price and limits,
///   that never interrupts the running period; at most one per shop;
/// - the Super Admin confirms the offline payment: the row becomes <see cref="SubscriptionStatus.Active"/> for one month
///   or one year from its start (which may be the end of the running period, for a renewal);
/// - a running paid period can be cancelled: it stays active until its end, then becomes Cancelled;
/// - when a period is over, it becomes Expired (or Cancelled after a cancellation).
/// Whether the shop may work is decided by the dates (<see cref="UsableAt"/>), not by a background task.
/// </summary>
public class Subscription : BaseTenantEntity
{
    public const int PaymentNoteMaxLength = 500;

    /// <summary>Reminders before the trial ends (D44).</summary>
    public static readonly TimeSpan TrialFirstReminder = TimeSpan.FromDays(3);

    /// <summary>Reminders before a paid period ends (D44).</summary>
    public static readonly TimeSpan PaidFirstReminder = TimeSpan.FromDays(7);

    /// <summary>Last reminder, for both.</summary>
    public static readonly TimeSpan FinalReminder = TimeSpan.FromDays(1);

    // Required by EF Core.
    private Subscription()
    {
    }

    public Store Store { get; private set; } = null!;

    /// <summary>Null for the free trial.</summary>
    public int? PlanId { get; private set; }
    public Plan? Plan { get; private set; }

    /// <summary>Copy of the plan's name when it was requested (D42). Null for the trial.</summary>
    public string? PlanName { get; private set; }

    public BillingPeriod? BillingPeriod { get; private set; }
    public SubscriptionStatus Status { get; private set; }

    public DateTimeOffset? TrialEndsAt { get; private set; }

    /// <summary>Paid period: first moment (included) and end (excluded). Set when the payment is confirmed.</summary>
    public DateTimeOffset? StartsAt { get; private set; }
    public DateTimeOffset? EndsAt { get; private set; }

    /// <summary>Price of the period, copied from the plan when requested (D42).</summary>
    public decimal? Price { get; private set; }

    /// <summary>Limits copied from the plan when requested (null = unlimited). Ignored for the trial.</summary>
    public int? MaxProducts { get; private set; }
    public int? MaxUsers { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }
    public string? RequestedByUserId { get; private set; }

    /// <summary>Amount actually received, written by the Super Admin when confirming the payment.</summary>
    public decimal? AmountPaid { get; private set; }

    /// <summary>Identity user id of the Super Admin who confirmed the offline payment.</summary>
    public string? ConfirmedByUserId { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>Free text about the offline payment (e.g. "virement reçu, réf. 1234").</summary>
    public string? PaymentNote { get; private set; }

    /// <summary>The Owner asked to stop at the end of the period (D43). The period stays active until <see cref="EndsAt"/>.</summary>
    public DateTimeOffset? CancellationRequestedAt { get; private set; }
    public string? CancellationRequestedByUserId { get; private set; }

    /// <summary>When the row left Trial / Pending / Active (expired, cancelled, withdrawn, replaced).</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Reminders already sent (D44): first one (3 or 7 days before) and last one (1 day before).</summary>
    public DateTimeOffset? FirstReminderSentAt { get; private set; }
    public DateTimeOffset? FinalReminderSentAt { get; private set; }

    public bool IsTrial => PlanId is null;

    /// <summary>End of the trial or of the paid period.</summary>
    public DateTimeOffset? PeriodEnd => IsTrial ? TrialEndsAt : EndsAt;

    /// <summary>Product limit while this row is the running one (null = unlimited).</summary>
    public int? ProductLimit => IsTrial ? TrialPolicy.MaxProducts : MaxProducts;

    /// <summary>User limit while this row is the running one (null = unlimited; the Owner counts, D37).</summary>
    public int? UserLimit => IsTrial ? TrialPolicy.MaxUsers : MaxUsers;

    public bool IsCancellationRequested => CancellationRequestedAt is not null;

    /// <summary>
    /// The rows that let the shop work at <paramref name="now"/>: a trial not over, or a confirmed paid period that
    /// has started and not ended. Usable in database queries.
    /// </summary>
    public static Expression<Func<Subscription, bool>> UsableAt(DateTimeOffset now) => s =>
        (s.Status == SubscriptionStatus.Trial && s.TrialEndsAt > now)
        || (s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now);

    /// <summary>Same rule as <see cref="UsableAt"/>, in memory.</summary>
    public bool IsUsable(DateTimeOffset now) => Status switch
    {
        SubscriptionStatus.Trial => TrialEndsAt > now,
        SubscriptionStatus.Active => StartsAt <= now && EndsAt > now,
        _ => false,
    };

    /// <summary>The free trial, created once with the shop (D18, D46).</summary>
    public static Subscription StartTrial(DateTimeOffset now) => new()
    {
        Status = SubscriptionStatus.Trial,
        TrialEndsAt = now.Add(TrialPolicy.Duration),
    };

    /// <summary>
    /// The Owner chooses (or renews) a plan: a new Pending row with a copy of the plan, waiting for the offline payment.
    /// The running period is not touched (D41).
    /// </summary>
    public static Subscription Request(Plan plan, BillingPeriod period, string userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (!plan.IsActive)
        {
            throw new DomainException("Ce plan n'est plus proposé. Choisissez-en un autre.");
        }

        if (!Enum.IsDefined(period))
        {
            throw new DomainException("Période de facturation inconnue.");
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException("L'auteur de la demande est obligatoire.");
        }

        return new Subscription
        {
            Plan = plan,
            PlanId = plan.Id,
            PlanName = plan.Name,
            BillingPeriod = period,
            Status = SubscriptionStatus.Pending,
            Price = plan.PriceFor(period),
            MaxProducts = plan.MaxProducts,
            MaxUsers = plan.MaxUsers,
            RequestedAt = now,
            RequestedByUserId = userId,
        };
    }

    /// <summary>
    /// The Super Admin confirmed the offline payment: the period runs from <paramref name="startsAt"/> for one month
    /// or one year. <paramref name="startsAt"/> is now, or the end of the running period for a renewal (D41).
    /// </summary>
    public void ConfirmPayment(
        string superAdminUserId, DateTimeOffset startsAt, DateTimeOffset now, decimal amountPaid, string? note)
    {
        if (Status != SubscriptionStatus.Pending || PlanId is null || BillingPeriod is null)
        {
            throw new DomainException("Seule une demande d'abonnement en attente peut être confirmée.");
        }

        if (string.IsNullOrWhiteSpace(superAdminUserId))
        {
            throw new DomainException("L'administrateur qui confirme le paiement est obligatoire.");
        }

        if (amountPaid <= 0 || decimal.Round(amountPaid, 3) != amountPaid)
        {
            throw new DomainException("Le montant reçu doit être supérieur à 0, avec 3 décimales au plus.");
        }

        if (startsAt < now)
        {
            throw new DomainException("Une période ne peut pas commencer dans le passé.");
        }

        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed is { Length: > PaymentNoteMaxLength })
        {
            throw new DomainException($"La note de paiement contient au plus {PaymentNoteMaxLength} caractères.");
        }

        Status = SubscriptionStatus.Active;
        StartsAt = startsAt;
        EndsAt = BillingPeriod == Enums.BillingPeriod.Yearly ? startsAt.AddYears(1) : startsAt.AddMonths(1);
        AmountPaid = amountPaid;
        ConfirmedByUserId = superAdminUserId;
        ConfirmedAt = now;
        PaymentNote = trimmed;
    }

    /// <summary>The Owner withdraws a request that is still waiting for the payment.</summary>
    public void Withdraw(DateTimeOffset now)
    {
        if (Status != SubscriptionStatus.Pending)
        {
            throw new DomainException("Seule une demande en attente peut être retirée.");
        }

        Status = SubscriptionStatus.Cancelled;
        EndedAt = now;
    }

    /// <summary>
    /// The Owner cancels the running paid period (D43): it stays active until its end, then becomes Cancelled.
    /// Asking twice is refused.
    /// </summary>
    public void RequestCancellation(string userId, DateTimeOffset now)
    {
        if (IsTrial || Status != SubscriptionStatus.Active || !IsUsable(now))
        {
            throw new DomainException("Seul un abonnement payé en cours peut être résilié.");
        }

        if (IsCancellationRequested)
        {
            throw new DomainException("La résiliation de cet abonnement a déjà été demandée.");
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new DomainException("L'auteur de la résiliation est obligatoire.");
        }

        CancellationRequestedAt = now;
        CancellationRequestedByUserId = userId;
    }

    /// <summary>A paid plan was confirmed during the trial: the trial ends now (D41).</summary>
    public void EndTrialEarly(DateTimeOffset now)
    {
        if (Status != SubscriptionStatus.Trial)
        {
            throw new DomainException("Seul un essai en cours peut être remplacé.");
        }

        Status = SubscriptionStatus.Expired;
        EndedAt = now;
    }

    /// <summary>Another plan was confirmed: this paid period stops now (no refund, D41).</summary>
    public void EndForPlanChange(DateTimeOffset now)
    {
        if (IsTrial || Status != SubscriptionStatus.Active)
        {
            throw new DomainException("Seul un abonnement payé en cours peut être remplacé.");
        }

        Status = SubscriptionStatus.Expired;
        EndsAt = now < EndsAt ? now : EndsAt;
        EndedAt = now;
    }

    /// <summary>
    /// Called by the hourly task: a trial or paid period whose end has passed becomes Expired, or Cancelled when its
    /// cancellation was requested (D43, D44). Returns false when there is nothing to close.
    /// </summary>
    public bool CloseIfEnded(DateTimeOffset now)
    {
        if (Status is not (SubscriptionStatus.Trial or SubscriptionStatus.Active) || PeriodEnd is not { } end || end > now)
        {
            return false;
        }

        Status = Status == SubscriptionStatus.Active && IsCancellationRequested
            ? SubscriptionStatus.Cancelled
            : SubscriptionStatus.Expired;
        EndedAt = now;
        return true;
    }

    /// <summary>
    /// Which reminder is due now (D44): none, the first one (3 days before a trial's end, 7 days before a paid
    /// period's end) or the final one (1 day before). A reminder is never sent twice; when both are due, only the final one.
    /// </summary>
    public SubscriptionReminder DueReminder(DateTimeOffset now)
    {
        if (!IsUsable(now) || PeriodEnd is not { } end || IsCancellationRequested)
        {
            return SubscriptionReminder.None;
        }

        var left = end - now;
        if (left <= FinalReminder)
        {
            return FinalReminderSentAt is null ? SubscriptionReminder.Final : SubscriptionReminder.None;
        }

        var first = IsTrial ? TrialFirstReminder : PaidFirstReminder;
        return left <= first && FirstReminderSentAt is null ? SubscriptionReminder.First : SubscriptionReminder.None;
    }

    public void MarkReminderSent(SubscriptionReminder reminder, DateTimeOffset now)
    {
        switch (reminder)
        {
            case SubscriptionReminder.First:
                FirstReminderSentAt ??= now;
                break;
            case SubscriptionReminder.Final:
                FirstReminderSentAt ??= now;
                FinalReminderSentAt ??= now;
                break;
        }
    }
}

/// <summary>Reminder before the end of a trial or a paid period (D44).</summary>
public enum SubscriptionReminder
{
    None = 0,
    First = 1,
    Final = 2
}
