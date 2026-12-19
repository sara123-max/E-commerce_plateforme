namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Platform-level ASP.NET Identity roles. Shop roles are NOT Identity roles:
/// they live in <c>StoreMember.Role</c> (one role per shop, decision D11).
/// </summary>
public abstract class Roles
{
    /// <summary>TuniShop platform administrator (manages shops, plans and subscriptions).</summary>
    public const string SuperAdmin = nameof(SuperAdmin);
}
