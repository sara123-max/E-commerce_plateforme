using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Links a staff account (ASP.NET Identity user) to a shop with one of the 5 fixed roles.
/// Tenant-owned. An account appears at most once per shop, and every shop has exactly one Owner
/// (both enforced by unique indexes). One account may belong to several shops.
/// </summary>
public class StoreMember : BaseTenantEntity
{
    // Required by EF Core.
    private StoreMember()
    {
    }

    public Store Store { get; private set; } = null!;

    /// <summary>Identity user id of the staff account.</summary>
    public string UserId { get; private set; } = string.Empty;

    public StoreRole Role { get; private set; }
    public MemberStatus Status { get; private set; }

    public DateTimeOffset? InvitedAt { get; private set; }
    public DateTimeOffset? JoinedAt { get; private set; }

    /// <summary>The merchant who creates the shop becomes its Owner, active immediately.</summary>
    public static StoreMember CreateOwner(string userId, DateTimeOffset now) => new()
    {
        UserId = RequireUserId(userId),
        Role = StoreRole.Owner,
        Status = MemberStatus.Active,
        JoinedAt = now,
    };

    /// <summary>Invites a staff member. Nobody can be invited as Owner.</summary>
    public static StoreMember Invite(string userId, StoreRole role, DateTimeOffset now)
    {
        EnsureNotOwnerRole(role);

        return new StoreMember
        {
            UserId = RequireUserId(userId),
            Role = role,
            Status = MemberStatus.Invited,
            InvitedAt = now,
        };
    }

    /// <summary>
    /// A person who accepted a staff invitation (D52): active immediately, with the role chosen by the inviter.
    /// </summary>
    public static StoreMember JoinFromInvitation(string userId, StoreRole role, DateTimeOffset invitedAt, DateTimeOffset now)
    {
        EnsureNotOwnerRole(role);

        return new StoreMember
        {
            UserId = RequireUserId(userId),
            Role = role,
            Status = MemberStatus.Active,
            InvitedAt = invitedAt,
            JoinedAt = now,
        };
    }

    public bool IsActive => Status == MemberStatus.Active;

    public void AcceptInvitation(DateTimeOffset now)
    {
        if (Status != MemberStatus.Invited)
        {
            throw new DomainException("Cette invitation n'est plus valide.");
        }

        Status = MemberStatus.Active;
        JoinedAt = now;
    }

    public void ChangeRole(StoreRole role)
    {
        if (Role == StoreRole.Owner)
        {
            throw new DomainException("Le rôle du propriétaire ne peut pas être modifié.");
        }

        EnsureNotOwnerRole(role);
        Role = role;
    }

    public void Disable()
    {
        if (Role == StoreRole.Owner)
        {
            throw new DomainException("Le propriétaire de la boutique ne peut pas être désactivé.");
        }

        Status = MemberStatus.Disabled;
    }

    public void Enable()
    {
        if (Status != MemberStatus.Disabled)
        {
            throw new DomainException("Seul un membre désactivé peut être réactivé.");
        }

        Status = MemberStatus.Active;
    }

    private static void EnsureNotOwnerRole(StoreRole role)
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

    private static string RequireUserId(string userId) =>
        string.IsNullOrWhiteSpace(userId)
            ? throw new DomainException("Le compte utilisateur est obligatoire.")
            : userId;
}
