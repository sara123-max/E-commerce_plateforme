using System.Text.RegularExpressions;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Members;

/// <summary>The user managing the team: account id and role in the CURRENT shop (both resolved by the server).</summary>
internal sealed record TeamActor(string UserId, StoreRole Role)
{
    /// <summary>
    /// The role comes from the tenant resolution (database), never from the request or the token. The Super Admin in a
    /// support access acts with the Owner's rights (D19).
    /// </summary>
    public static TeamActor Current(IUser user, ICurrentMembership membership) =>
        new(
            user.Id ?? throw new AuthenticationFailedException("Session invalide. Veuillez vous reconnecter."),
            membership.Role ?? throw new AccessDeniedException("Vous n'avez pas accès à l'équipe de cette boutique."));
}

/// <summary>Who may manage whom in a shop's team (D52).</summary>
internal static class TeamRules
{
    /// <summary>
    /// The Owner manages every role but the Owner. An Administrator manages only the roles below Administrator
    /// (product manager, order manager, customer service). The Owner can never be invited, disabled or removed.
    /// </summary>
    public static bool CanManageRole(StoreRole actor, StoreRole target) =>
        target != StoreRole.Owner
        && (actor == StoreRole.Owner || (actor == StoreRole.Administrator && target != StoreRole.Administrator));

    /// <summary><see cref="CanManageRole"/>, and nobody acts on their own membership.</summary>
    public static bool CanManageMember(TeamActor actor, string memberUserId, StoreRole memberRole) =>
        memberUserId != actor.UserId && CanManageRole(actor.Role, memberRole);

    public static void EnsureCanManageRole(TeamActor actor, StoreRole target)
    {
        if (!CanManageRole(actor.Role, target))
        {
            throw new AccessDeniedException(target == StoreRole.Owner
                ? "Le propriétaire de la boutique ne peut pas être modifié."
                : "Un administrateur ne peut gérer que les gestionnaires et le service client.");
        }
    }

    public static string RoleLabel(StoreRole role) => role switch
    {
        StoreRole.Owner => "Propriétaire",
        StoreRole.Administrator => "Administrateur",
        StoreRole.ProductManager => "Gestionnaire produits",
        StoreRole.OrderManager => "Gestionnaire commandes",
        StoreRole.CustomerService => "Service client",
        _ => role.ToString(),
    };
}

/// <summary>An invitation's contact: one email or one phone number, in its normalised form.</summary>
internal static partial class StaffContact
{
    public const string InvalidMessage = "Indiquez une adresse e-mail ou un numéro de téléphone valide.";

    public static (VerificationChannel Channel, string Contact)? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim();

        if (value.Contains('@'))
        {
            return value.Length <= 256 && EmailFormat().IsMatch(value)
                ? (VerificationChannel.Email, ContactNormalizer.NormalizeEmail(value)!)
                : null;
        }

        return ContactNormalizer.NormalizePhone(value) is { } phone ? (VerificationChannel.Sms, phone) : null;
    }

    /// <summary>The (email, phone) pair used to look up a staff account with this contact.</summary>
    public static (string? Email, string? Phone) AsLookup(VerificationChannel channel, string contact) =>
        channel == VerificationChannel.Email ? (contact, null) : (null, contact);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailFormat();
}
