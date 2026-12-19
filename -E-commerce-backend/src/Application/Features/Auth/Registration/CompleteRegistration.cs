using System.Globalization;
using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using CleanArchitecture.Application.Features.Auth.Common;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.Auth.Registration;

/// <summary>
/// Sign-up step 3: full name, shop name, subdomain. Creates, in ONE transaction, the account, the shop,
/// the Owner membership and the 14-day trial (D1, D2, D5, D18). Then opens a session.
/// </summary>
public sealed record CompleteRegistrationCommand(
    Guid RegistrationId,
    string RegistrationTicket,
    string FullName,
    string StoreName,
    string Subdomain,
    string? IpAddress) : IRequest<IssuedSession>;

public sealed class CompleteRegistrationCommandValidator : AbstractValidator<CompleteRegistrationCommand>
{
    public CompleteRegistrationCommandValidator()
    {
        RuleFor(x => x.RegistrationTicket)
            .NotEmpty().WithMessage("Votre vérification a expiré. Veuillez recommencer l'inscription.")
            .OverridePropertyName("registrationTicket");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom complet est obligatoire.")
            .MaximumLength(150).WithMessage("Le nom complet est trop long (150 caractères maximum).")
            .OverridePropertyName("fullName");

        RuleFor(x => x.StoreName)
            .NotEmpty().WithMessage("Le nom de la boutique est obligatoire.")
            .MaximumLength(200).WithMessage("Le nom de la boutique est trop long (200 caractères maximum).")
            .OverridePropertyName("storeName");

        RuleFor(x => x.Subdomain)
            .NotEmpty().WithMessage("Le sous-domaine est obligatoire.")
            .OverridePropertyName("subdomain");
    }
}

public sealed class CompleteRegistrationCommandHandler : IRequestHandler<CompleteRegistrationCommand, IssuedSession>
{
    private readonly IApplicationDbContext _context;
    private readonly IUserAccounts _accounts;
    private readonly ITenantContext _tenantContext;
    private readonly SessionIssuer _sessions;
    private readonly TimeProvider _timeProvider;
    private readonly AuditTrail _audit;

    public CompleteRegistrationCommandHandler(
        IApplicationDbContext context,
        IUserAccounts accounts,
        ITenantContext tenantContext,
        SessionIssuer sessions,
        TimeProvider timeProvider,
        AuditTrail audit)
    {
        _context = context;
        _accounts = accounts;
        _tenantContext = tenantContext;
        _sessions = sessions;
        _timeProvider = timeProvider;
        _audit = audit;
    }

    public async Task<IssuedSession> Handle(CompleteRegistrationCommand request, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        var registration = await _context.PendingRegistrations
            .FirstOrDefaultAsync(r => r.PublicId == request.RegistrationId && r.CompletedAt == null, cancellationToken);

        if (registration is null || !registration.HasValidTicket(SecureTokens.Hash(request.RegistrationTicket), now))
        {
            throw AuthErrors.Field("registrationTicket", "Votre vérification a expiré. Veuillez recommencer l'inscription.");
        }

        string subdomain;
        try
        {
            subdomain = Store.NormalizeSubdomain(request.Subdomain);
        }
        catch (DomainException ex)
        {
            throw AuthErrors.Field("subdomain", ex.Message);
        }

        if (await _context.Stores.AnyAsync(s => s.Subdomain == subdomain, cancellationToken))
        {
            throw AuthErrors.Field("subdomain", "Ce sous-domaine est déjà utilisé. Choisissez-en un autre.");
        }

        if (await _accounts.StaffContactInUseAsync(registration.Email, registration.Phone, cancellationToken))
        {
            throw AuthErrors.Field("registrationTicket", "Un compte existe déjà avec ce contact. Connectez-vous.");
        }

        string userId;
        int storeId;

        try
        {
            (userId, storeId) = await _context.ExecuteInTransactionAsync(async () =>
            {
                var newUserId = await _accounts.CreateStaffAccountAsync(
                    new NewStaffAccount(
                        request.FullName.Trim(),
                        registration.Email,
                        registration.Phone,
                        registration.PasswordHash,
                        EmailConfirmed: registration.Channel == VerificationChannel.Email,
                        PhoneConfirmed: registration.Channel == VerificationChannel.Sms),
                    cancellationToken);

                var store = Store.Create(request.StoreName, subdomain);
                store.Email = registration.Email;
                store.Phone = registration.Phone;
                _context.Stores.Add(store);
                await _context.SaveChangesAsync(cancellationToken); // assigns store.Id

                // Server-verified id of the shop just created (docs/multi-tenancy.md, "Shop creation").
                _tenantContext.SetStore(store.Id);

                _context.StoreMembers.Add(StoreMember.CreateOwner(newUserId, now));
                _context.Subscriptions.Add(Subscription.StartTrial(now));
                registration.Complete(now);

                // Saved in the same transaction: no audit line for a sign-up that was rolled back.
                var contact = registration.Email ?? registration.Phone;
                var storeKey = store.Id.ToString(CultureInfo.InvariantCulture);
                _audit.Add(new AuditEntry(AuditActions.AccountCreated, newUserId, contact, request.IpAddress, store.Id,
                    EntityType: "User", EntityId: newUserId));
                _audit.Add(new AuditEntry(AuditActions.StoreCreated, newUserId, contact, request.IpAddress, store.Id,
                    EntityType: nameof(Store), EntityId: storeKey,
                    NewValues: AuditTrail.Details(new { store.Name, store.Subdomain, subscription = "Trial" })));
                _audit.Add(new AuditEntry(AuditActions.MemberAdded, newUserId, contact, request.IpAddress, store.Id,
                    EntityType: nameof(StoreMember), EntityId: newUserId,
                    NewValues: AuditTrail.Details(new { role = nameof(StoreRole.Owner) })));

                await _context.SaveChangesAsync(cancellationToken);

                return (newUserId, store.Id);
            }, cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A simultaneous submission took the subdomain or the account first: nothing was saved (rollback).
            throw AuthErrors.Field(
                "subdomain", "Ce sous-domaine ou ce compte vient d'être utilisé. Choisissez un autre sous-domaine ou reconnectez-vous.");
        }

        return await _sessions.IssueAsync(userId, storeId, request.IpAddress, cancellationToken);
    }
}
