using System.Linq.Expressions;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// An invitation to join a shop's team (US-010…012, D52). Tenant-owned. The person may not have an account yet,
/// so the invitation is addressed to a normalised email or phone. Only the SHA-256 hash of the random link token is
/// stored; the link is valid 7 days and can be used once. The role is chosen by the inviter, never by the invited person.
/// A pending, unexpired invitation reserves a seat of the plan's user limit (D53).
/// </summary>
public class StaffInvitation : BaseTenantEntity
{
    // Required by EF Core.
    private StaffInvitation()
    {
    }

    public Store Store { get; private set; } = null!;

    public VerificationChannel Channel { get; private set; }

    /// <summary>Normalised email (lower-case) or E.164 phone number.</summary>
    public string Contact { get; private set; } = string.Empty;

    public StoreRole Role { get; private set; }
    public InvitationStatus Status { get; private set; }

    /// <summary>SHA-256 hash of the link token. The token itself is never stored or logged.</summary>
    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset InvitedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset LastSentAt { get; private set; }
    public int SendCount { get; private set; }

    public string InvitedByUserId { get; private set; } = string.Empty;
    public string? AcceptedByUserId { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public string? RevokedByUserId { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset ResendAvailableAt => LastSentAt + StaffInvitationPolicy.ResendCooldown;

    /// <summary>Pending and not expired: the link works and the invitation holds a seat.</summary>
    public bool IsOpenAt(DateTimeOffset now) => Status == InvitationStatus.Pending && ExpiresAt > now;

    /// <summary>Same rule as <see cref="IsOpenAt"/>, for database queries (seat counting).</summary>
    public static Expression<Func<StaffInvitation, bool>> OpenAt(DateTimeOffset now) =>
        i => i.Status == InvitationStatus.Pending && i.ExpiresAt > now;

    public static StaffInvitation Create(
        VerificationChannel channel, string contact, StoreRole role, string tokenHash, string invitedByUserId, DateTimeOffset now)
    {
        EnsureInvitableRole(role);

        if (string.IsNullOrWhiteSpace(contact))
        {
            throw new DomainException("Indiquez une adresse e-mail ou un numéro de téléphone.");
        }

        return new StaffInvitation
        {
            Channel = channel,
            Contact = contact,
            Role = role,
            Status = InvitationStatus.Pending,
            TokenHash = RequireHash(tokenHash),
            InvitedAt = now,
            ExpiresAt = now + StaffInvitationPolicy.Lifetime,
            LastSentAt = now,
            SendCount = 1,
            InvitedByUserId = RequireUser(invitedByUserId),
        };
    }

    /// <summary>
    /// Sends the invitation again with a NEW token (the previous link stops working) and a new 7-day validity.
    /// Refused during the 1-minute cooldown and after 5 sends.
    /// </summary>
    public void Resend(string newTokenHash, DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new DomainException("Cette invitation n'est plus en attente : elle ne peut pas être renvoyée.");
        }

        if (now < ResendAvailableAt)
        {
            throw new DomainException("Veuillez patienter une minute avant de renvoyer l'invitation.");
        }

        if (SendCount >= StaffInvitationPolicy.MaxSends)
        {
            throw new DomainException(
                $"Cette invitation a déjà été envoyée {StaffInvitationPolicy.MaxSends} fois. Annulez-la puis invitez à nouveau.");
        }

        TokenHash = RequireHash(newTokenHash);
        LastSentAt = now;
        ExpiresAt = now + StaffInvitationPolicy.Lifetime;
        SendCount++;
    }

    public void Revoke(string byUserId, DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new DomainException("Cette invitation n'est plus en attente.");
        }

        Status = InvitationStatus.Revoked;
        RevokedByUserId = RequireUser(byUserId);
        RevokedAt = now;
    }

    /// <summary>Single use: once accepted, the link no longer works.</summary>
    public void Accept(string userId, DateTimeOffset now)
    {
        if (!IsOpenAt(now))
        {
            throw new DomainException("Cette invitation n'est plus valide.");
        }

        Status = InvitationStatus.Accepted;
        AcceptedByUserId = RequireUser(userId);
        AcceptedAt = now;
    }

    /// <summary>Closes an expired pending invitation, so a new one can be sent to the same contact.</summary>
    public void MarkExpired(DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending || ExpiresAt > now)
        {
            throw new DomainException("Seule une invitation expirée peut être close.");
        }

        Status = InvitationStatus.Expired;
    }

    private static void EnsureInvitableRole(StoreRole role)
    {
        if (role == StoreRole.Owner)
        {
            throw new DomainException("Une boutique n'a qu'un seul propriétaire.");
        }

        if (!Enum.IsDefined(role))
        {
            throw new DomainException("Rôle inconnu.");
        }
    }

    private static string RequireHash(string hash) =>
        string.IsNullOrWhiteSpace(hash) ? throw new ArgumentException("A token hash is required.", nameof(hash)) : hash;

    private static string RequireUser(string userId) =>
        string.IsNullOrWhiteSpace(userId) ? throw new DomainException("Le compte utilisateur est obligatoire.") : userId;
}
