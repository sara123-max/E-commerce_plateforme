using CleanArchitecture.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>
/// A login account (platform-level, NOT tenant-filtered).
/// Staff and platform admins: email and phone unique across the platform; UserName = email.
/// Customers (decision D13): unique per shop only; UserName = "&lt;storeId&gt;:&lt;normalized email or phone&gt;",
/// and the shop-specific data lives in <c>Customer</c> (Domain).
/// </summary>
public class ApplicationUser : IdentityUser
{
    public const int FullNameMaxLength = 150;

    public string FullName { get; set; } = string.Empty;

    public UserKind Kind { get; set; } = UserKind.Staff;

    /// <summary>Disabled accounts cannot sign in (checked in Phase 2), whatever their shop memberships.</summary>
    public bool IsDisabled { get; set; }
}
