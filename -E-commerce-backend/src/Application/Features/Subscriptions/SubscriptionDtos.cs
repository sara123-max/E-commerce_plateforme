using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Subscriptions;

/// <summary>A SaaS plan as merchants and visitors see it (D7). Null limits = unlimited.</summary>
public sealed record PlanDto(
    int Id, string Name, decimal MonthlyPrice, decimal YearlyPrice, int? MaxProducts, int? MaxUsers, bool IsActive, int SortOrder)
{
    public static PlanDto From(Plan p) =>
        new(p.Id, p.Name, p.MonthlyPrice, p.YearlyPrice, p.MaxProducts, p.MaxUsers, p.IsActive, p.SortOrder);
}

/// <summary>
/// One subscription row as the merchant sees it (no internal payment note, no admin id).
/// <see cref="MaxProducts"/> / <see cref="MaxUsers"/>: the limits that apply while it runs (trial limits for the trial;
/// null = unlimited).
/// </summary>
public sealed record SubscriptionDto(
    int Id,
    bool IsTrial,
    int? PlanId,
    string? PlanName,
    BillingPeriod? BillingPeriod,
    SubscriptionStatus Status,
    DateTimeOffset? TrialEndsAt,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal? Price,
    int? MaxProducts,
    int? MaxUsers,
    DateTimeOffset? RequestedAt,
    decimal? AmountPaid,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancellationRequestedAt,
    DateTimeOffset? EndedAt)
{
    public static SubscriptionDto From(Subscription s) => new(
        s.Id, s.IsTrial, s.PlanId, s.PlanName, s.BillingPeriod, s.Status, s.TrialEndsAt, s.StartsAt, s.EndsAt, s.Price,
        s.ProductLimit, s.UserLimit, s.RequestedAt, s.AmountPaid, s.ConfirmedAt, s.CancellationRequestedAt, s.EndedAt);
}

/// <summary>What the shop uses against its running limits (null limit = unlimited, D37).</summary>
public sealed record SubscriptionUsageDto(int Products, int? MaxProducts, int Users, int? MaxUsers);

/// <summary>
/// The shop's subscription state (merchant dashboard):
/// <see cref="Current"/> = the running trial or paid period (null when everything is over: read-only, D39);
/// <see cref="Next"/> = a paid period that starts later (a confirmed renewal);
/// <see cref="Pending"/> = a request waiting for the Super Admin to confirm its offline payment.
/// </summary>
public sealed record CurrentSubscriptionDto(
    SubscriptionDto? Current,
    SubscriptionDto? Next,
    SubscriptionDto? Pending,
    ShopAccess Access,
    SubscriptionUsageDto Usage,
    bool CanRequest,
    bool CanRenew,
    bool CanCancel);
