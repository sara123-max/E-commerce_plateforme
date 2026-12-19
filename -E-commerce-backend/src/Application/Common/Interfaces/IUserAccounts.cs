using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>A new merchant account, created at sign-up step 3 from a verified <c>PendingRegistration</c>.</summary>
public sealed record NewStaffAccount(
    string FullName, string? Email, string? Phone, string PasswordHash, bool EmailConfirmed, bool PhoneConfirmed);

/// <summary>
/// A new customer account of ONE shop (D13), created when the storefront sign-up code is verified.
/// The same email or phone can be a customer of several shops: one account per shop.
/// </summary>
public sealed record NewCustomerAccount(
    int StoreId, string FullName, string? Email, string? Phone, string PasswordHash, bool EmailConfirmed, bool PhoneConfirmed);

public enum CredentialStatus
{
    Success = 1,
    Invalid = 2,
    LockedOut = 3,
    Disabled = 4
}

/// <param name="UserId">Set whenever the account exists (also on failures, for the audit log; never sent to the client).</param>
/// <param name="LockoutStarted">This failed attempt has just locked the account.</param>
public sealed record CredentialCheck(CredentialStatus Status, string? UserId = null, bool LockoutStarted = false);

/// <summary>What the application needs to know about a login account (never the password hash).</summary>
public sealed record AccountInfo(
    string Id, string FullName, string? Email, string? Phone, UserKind Kind, bool IsDisabled, IReadOnlyList<string> PlatformRoles);

public sealed record AccountSummary(string Id, string FullName, string? Email, string? Phone);

public sealed record PasswordResetResult(bool Succeeded, bool InvalidToken, IReadOnlyList<string> PasswordErrors)
{
    public static readonly PasswordResetResult Ok = new(true, false, []);
    public static readonly PasswordResetResult Invalid = new(false, true, []);

    public static PasswordResetResult Weak(IReadOnlyList<string> errors) => new(false, false, errors);
}

/// <summary>Login accounts (ASP.NET Identity lives in Infrastructure).</summary>
public interface IUserAccounts
{
    /// <summary>
    /// True when a staff or platform account already uses this email or phone (unique across the platform).
    /// Customer accounts are ignored: they are unique per shop only (D13).
    /// </summary>
    Task<bool> StaffContactInUseAsync(string? normalizedEmail, string? normalizedPhone, CancellationToken cancellationToken);

    /// <summary>Creates a staff account with an already hashed password. Returns the new user id.</summary>
    Task<string> CreateStaffAccountAsync(NewStaffAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Checks a staff / platform account's password (customers excluded). Applies Identity's lockout
    /// (5 failures = 15 minutes). Spends the same time whether or not the account exists.
    /// </summary>
    Task<CredentialCheck> CheckCredentialsAsync(
        string? normalizedEmail, string? normalizedPhone, string password, CancellationToken cancellationToken);

    /// <summary>Creates a customer account (Kind = Customer) with an already hashed password. Returns the new user id.</summary>
    Task<string> CreateCustomerAccountAsync(NewCustomerAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Checks a CUSTOMER account's password. The caller has already found the account among the customers of
    /// the current shop (null = no such customer: the same time is spent, no enumeration). Same lockout as staff.
    /// </summary>
    Task<CredentialCheck> CheckCustomerPasswordAsync(string? userId, string password, CancellationToken cancellationToken);

    Task<AccountInfo?> GetAccountAsync(string userId, CancellationToken cancellationToken);

    /// <summary>The staff / platform account using this email or phone (customers excluded), or null.</summary>
    Task<AccountInfo?> FindStaffByContactAsync(string? normalizedEmail, string? normalizedPhone, CancellationToken cancellationToken);

    /// <summary>Names and contacts of several accounts (e.g. a shop's staff list).</summary>
    Task<IReadOnlyDictionary<string, AccountSummary>> GetSummariesAsync(
        IReadOnlyCollection<string> userIds, CancellationToken cancellationToken);

    /// <summary>ASP.NET Identity reset token (1 hour, invalid as soon as the password changes).</summary>
    Task<string> CreatePasswordResetTokenAsync(string userId);

    /// <summary>Email-link reset: checks the Identity token, the password rules, then unlocks the account.</summary>
    Task<PasswordResetResult> ResetPasswordWithTokenAsync(string userId, string token, string newPassword);

    /// <summary>
    /// SMS reset: ONLY call after the SMS code was verified by the caller. Applies the password rules
    /// and unlocks the account.
    /// </summary>
    Task<PasswordResetResult> ResetPasswordAfterCodeCheckAsync(string userId, string newPassword);
}
