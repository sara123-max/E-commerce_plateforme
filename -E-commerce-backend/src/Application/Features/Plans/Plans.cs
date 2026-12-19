using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Common.Tenancy;
using CleanArchitecture.Application.Features.Subscriptions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Plans;

// SaaS plans (US-055, US-061, D7, D42). Plans is a platform table. Limits and prices come from the database only:
// nothing else in the code knows "100 products" or "110 DT" (the trial limits are TrialPolicy, D7).

/// <summary>The plans a merchant (or a visitor of the pricing page) can choose: active ones, in display order.</summary>
public sealed record GetPlansQuery : IRequest<IReadOnlyList<PlanDto>>;

public sealed record GetPlanQuery(int Id) : IRequest<PlanDto>;

/// <summary>A plan seen by the Super Admin, with the number of shops whose running paid period uses it.</summary>
public sealed record AdminPlanDto(PlanDto Plan, int ActiveSubscriptions, int PendingRequests, DateTimeOffset Created, DateTimeOffset LastModified);

/// <summary>Every plan, active or not (Super Admin).</summary>
public sealed record GetAdminPlansQuery : IRequest<IReadOnlyList<AdminPlanDto>>;

/// <param name="MaxProducts">Null = unlimited.</param>
/// <param name="MaxUsers">Null = unlimited (the Owner counts, D37).</param>
public sealed record CreatePlanCommand(
    string Name, decimal MonthlyPrice, decimal YearlyPrice, int? MaxProducts, int? MaxUsers, int SortOrder, bool IsActive = true)
    : IRequest<AdminPlanDto>, IPlanFields;

/// <summary>Changes a plan for future requests only: subscriptions keep their copy (D42).</summary>
public sealed record UpdatePlanCommand(
    int Id, string Name, decimal MonthlyPrice, decimal YearlyPrice, int? MaxProducts, int? MaxUsers, int SortOrder)
    : IRequest<AdminPlanDto>, IPlanFields;

/// <summary>Activates or deactivates a plan (a deactivated plan cannot be chosen; running subscriptions continue).</summary>
public sealed record SetPlanStatusCommand(int Id, bool IsActive) : IRequest<AdminPlanDto>;

public interface IPlanFields
{
    string Name { get; }
    decimal MonthlyPrice { get; }
    decimal YearlyPrice { get; }
    int? MaxProducts { get; }
    int? MaxUsers { get; }
    int SortOrder { get; }
}

public abstract class PlanFieldsValidator<T> : AbstractValidator<T>
    where T : IPlanFields
{
    protected PlanFieldsValidator()
    {
        RuleFor(c => c.Name)
            .Must(n => n is not null && n.Trim().Length is >= Plan.NameMinLength and <= Plan.NameMaxLength)
            .WithMessage("Le nom du plan contient 2 à 50 caractères.")
            .OverridePropertyName("name");
        RuleFor(c => c.MonthlyPrice)
            .Must(ValidPrice).WithMessage("Le prix mensuel doit être supérieur à 0 (3 décimales au plus).")
            .OverridePropertyName("monthlyPrice");
        RuleFor(c => c.YearlyPrice)
            .Must(ValidPrice).WithMessage("Le prix annuel doit être supérieur à 0 (3 décimales au plus).")
            .OverridePropertyName("yearlyPrice");
        RuleFor(c => c.MaxProducts)
            .InclusiveBetween(1, Plan.MaxLimit).When(c => c.MaxProducts is not null)
            .WithMessage("Le nombre de produits doit être compris entre 1 et 1 000 000 (vide = illimité).")
            .OverridePropertyName("maxProducts");
        RuleFor(c => c.MaxUsers)
            .InclusiveBetween(1, Plan.MaxLimit).When(c => c.MaxUsers is not null)
            .WithMessage("Le nombre d'utilisateurs doit être compris entre 1 et 1 000 000 (vide = illimité).")
            .OverridePropertyName("maxUsers");
        RuleFor(c => c.SortOrder)
            .InclusiveBetween(0, 1000).WithMessage("L'ordre d'affichage doit être compris entre 0 et 1000.")
            .OverridePropertyName("sortOrder");
    }

    private static bool ValidPrice(decimal price) => price > 0 && price <= Plan.MaxPrice && decimal.Round(price, 3) == price;
}

public sealed class CreatePlanCommandValidator : PlanFieldsValidator<CreatePlanCommand>;

public sealed class UpdatePlanCommandValidator : PlanFieldsValidator<UpdatePlanCommand>;

public sealed class GetPlansQueryHandler :
    IRequestHandler<GetPlansQuery, IReadOnlyList<PlanDto>>,
    IRequestHandler<GetPlanQuery, PlanDto>
{
    private readonly IApplicationDbContext _context;

    public GetPlansQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PlanDto>> Handle(GetPlansQuery request, CancellationToken cancellationToken)
    {
        var plans = await _context.Plans.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);
        return [.. plans.Select(PlanDto.From)];
    }

    /// <summary>A deactivated plan is not offered any more: it is "not found" for merchants.</summary>
    public async Task<PlanDto> Handle(GetPlanQuery request, CancellationToken cancellationToken)
    {
        var plan = await _context.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id && p.IsActive, cancellationToken)
                   ?? throw new ResourceNotFoundException("Ce plan est introuvable.");
        return PlanDto.From(plan);
    }
}

/// <summary>Super Admin plan management (US-055, US-061). Each change is audited with the old and new values.</summary>
public sealed class AdminPlanHandlers :
    IRequestHandler<GetAdminPlansQuery, IReadOnlyList<AdminPlanDto>>,
    IRequestHandler<CreatePlanCommand, AdminPlanDto>,
    IRequestHandler<UpdatePlanCommand, AdminPlanDto>,
    IRequestHandler<SetPlanStatusCommand, AdminPlanDto>
{
    private static readonly string[] TenantFilter = [TenantQueryFilter.Name];

    private readonly IApplicationDbContext _context;
    private readonly IUser _user;
    private readonly IUserAccounts _accounts;
    private readonly TimeProvider _time;
    private readonly AuditTrail _audit;

    public AdminPlanHandlers(IApplicationDbContext context, IUser user, IUserAccounts accounts, TimeProvider time, AuditTrail audit)
    {
        _context = context;
        _user = user;
        _accounts = accounts;
        _time = time;
        _audit = audit;
    }

    public async Task<IReadOnlyList<AdminPlanDto>> Handle(GetAdminPlansQuery request, CancellationToken cancellationToken)
    {
        var plans = await _context.Plans.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(cancellationToken);
        var result = new List<AdminPlanDto>(plans.Count);
        foreach (var plan in plans)
        {
            result.Add(await ToDtoAsync(plan, cancellationToken));
        }

        return result;
    }

    public async Task<AdminPlanDto> Handle(CreatePlanCommand request, CancellationToken cancellationToken)
    {
        await EnsureNameIsFreeAsync(request.Name, exceptId: null, cancellationToken);
        var plan = Plan.Create(
            request.Name, request.MonthlyPrice, request.YearlyPrice, request.MaxProducts, request.MaxUsers, request.SortOrder);
        plan.SetActive(request.IsActive);

        _context.Plans.Add(plan);
        await SaveAsync(cancellationToken);
        await AuditAsync(AuditActions.PlanCreated, plan, oldValues: null, cancellationToken);

        return await ToDtoAsync(plan, cancellationToken);
    }

    public async Task<AdminPlanDto> Handle(UpdatePlanCommand request, CancellationToken cancellationToken)
    {
        var plan = await FindAsync(request.Id, cancellationToken);
        await EnsureNameIsFreeAsync(request.Name, plan.Id, cancellationToken);
        var before = Snapshot(plan);

        plan.Update(request.Name, request.MonthlyPrice, request.YearlyPrice, request.MaxProducts, request.MaxUsers, request.SortOrder);

        await SaveAsync(cancellationToken);
        await AuditAsync(AuditActions.PlanUpdated, plan, before, cancellationToken);
        return await ToDtoAsync(plan, cancellationToken);
    }

    public async Task<AdminPlanDto> Handle(SetPlanStatusCommand request, CancellationToken cancellationToken)
    {
        var plan = await FindAsync(request.Id, cancellationToken);
        if (plan.IsActive != request.IsActive)
        {
            var before = Snapshot(plan);
            plan.SetActive(request.IsActive);
            await SaveAsync(cancellationToken);
            await AuditAsync(request.IsActive ? AuditActions.PlanActivated : AuditActions.PlanDeactivated, plan, before, cancellationToken);
        }

        return await ToDtoAsync(plan, cancellationToken);
    }

    private async Task<Plan> FindAsync(int id, CancellationToken cancellationToken) =>
        await _context.Plans.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
        ?? throw new ResourceNotFoundException("Ce plan est introuvable.");

    private async Task EnsureNameIsFreeAsync(string name, int? exceptId, CancellationToken cancellationToken)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        if (await _context.Plans.AnyAsync(p => p.Name.ToLower() == normalized && p.Id != (exceptId ?? 0), cancellationToken))
        {
            throw FieldErrors.For("name", "Un plan porte déjà ce nom.");
        }
    }

    /// <summary>The unique index on the name is the last guard against two simultaneous creations.</summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw FieldErrors.For("name", "Un plan porte déjà ce nom.");
        }
    }

    private async Task AuditAsync(string action, Plan plan, string? oldValues, CancellationToken cancellationToken)
    {
        var userId = _user.Id;
        var account = userId is null ? null : await _accounts.GetAccountAsync(userId, cancellationToken);
        await _audit.WriteNowAsync(
            new AuditEntry(
                action, userId, account?.Email ?? account?.Phone, IpAddress: null, StoreId: null, nameof(Plan),
                plan.Id.ToString(CultureInfo.InvariantCulture), Snapshot(plan), oldValues),
            cancellationToken);
    }

    private static string Snapshot(Plan p) => AuditTrail.Details(new
    {
        p.Name, p.MonthlyPrice, p.YearlyPrice, p.MaxProducts, p.MaxUsers, p.SortOrder, p.IsActive,
    });

    private async Task<AdminPlanDto> ToDtoAsync(Plan plan, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        // Super Admin path: counts across every shop (only the tenant filter is ignored, explicitly).
        var subscriptions = _context.Subscriptions.IgnoreQueryFilters(TenantFilter).Where(s => s.PlanId == plan.Id);
        var active = await subscriptions.CountAsync(
            s => s.Status == SubscriptionStatus.Active && s.StartsAt <= now && s.EndsAt > now, cancellationToken);
        var pending = await subscriptions.CountAsync(s => s.Status == SubscriptionStatus.Pending, cancellationToken);

        return new AdminPlanDto(PlanDto.From(plan), active, pending, plan.Created, plan.LastModified);
    }
}
