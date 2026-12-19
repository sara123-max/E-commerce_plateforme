using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Data;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Infrastructure.Identity;

public sealed class UserAccounts : IUserAccounts
{
    /// <summary>Hash compared when the account does not exist, so the answer takes the same time (no enumeration by timing).</summary>
    private static readonly string DummyPasswordHash =
        new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), "not-a-real-password-0");

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserAccounts(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    /// <summary>Staff and platform accounts with this email or phone (customers are unique per shop only).</summary>
    private IQueryable<ApplicationUser> StaffByContact(string? normalizedEmail, string? normalizedPhone)
    {
        // Identity stores emails upper-cased in NormalizedEmail.
        var identityEmail = normalizedEmail?.ToUpperInvariant();

        return _context.Users.Where(
            u => u.Kind != UserKind.Customer
                 && ((identityEmail != null && u.NormalizedEmail == identityEmail)
                     || (normalizedPhone != null && u.PhoneNumber == normalizedPhone)));
    }

    public Task<bool> StaffContactInUseAsync(string? normalizedEmail, string? normalizedPhone, CancellationToken cancellationToken) =>
        StaffByContact(normalizedEmail, normalizedPhone).AnyAsync(cancellationToken);

    public async Task<string> CreateStaffAccountAsync(NewStaffAccount account, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser
        {
            // Staff log in with their email or phone; the user name is that contact.
            UserName = account.Email ?? account.Phone,
            Email = account.Email,
            EmailConfirmed = account.EmailConfirmed,
            PhoneNumber = account.Phone,
            PhoneNumberConfirmed = account.PhoneConfirmed,
            FullName = account.FullName,
            Kind = UserKind.Staff,
            // Hash computed at sign-up step 1 (the password itself was never stored).
            PasswordHash = account.PasswordHash,
        };

        var result = await _userManager.CreateAsync(user);

        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure("contact", e.Description)));
        }

        return user.Id;
    }

    public async Task<CredentialCheck> CheckCredentialsAsync(
        string? normalizedEmail, string? normalizedPhone, string password, CancellationToken cancellationToken) =>
        await CheckPasswordAsync(
            await StaffByContact(normalizedEmail, normalizedPhone).FirstOrDefaultAsync(cancellationToken), password);

    public async Task<string> CreateCustomerAccountAsync(NewCustomerAccount account, CancellationToken cancellationToken)
    {
        var contact = account.Email ?? account.Phone
                      ?? throw new ArgumentException("An email or a phone is required.", nameof(account));

        var user = new ApplicationUser
        {
            // Unique per shop only (D13): "<storeId>:<email or phone>".
            UserName = $"{account.StoreId}:{contact}",
            Email = account.Email,
            EmailConfirmed = account.EmailConfirmed,
            PhoneNumber = account.Phone,
            PhoneNumberConfirmed = account.PhoneConfirmed,
            FullName = account.FullName,
            Kind = UserKind.Customer,
            // Hash computed when the sign-up started (the password itself was never stored).
            PasswordHash = account.PasswordHash,
        };

        var result = await _userManager.CreateAsync(user);

        if (!result.Succeeded)
        {
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure("contact", e.Description)));
        }

        return user.Id;
    }

    public async Task<CredentialCheck> CheckCustomerPasswordAsync(string? userId, string password, CancellationToken cancellationToken)
    {
        var user = userId is null
            ? null
            : await _context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Kind == UserKind.Customer, cancellationToken);

        return await CheckPasswordAsync(user, password);
    }

    /// <summary>Password check with Identity's lockout (5 failures = 15 minutes); same time spent for an unknown account.</summary>
    private async Task<CredentialCheck> CheckPasswordAsync(ApplicationUser? user, string password)
    {
        if (user is null)
        {
            _userManager.PasswordHasher.VerifyHashedPassword(new ApplicationUser(), DummyPasswordHash, password);
            return new CredentialCheck(CredentialStatus.Invalid);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return new CredentialCheck(CredentialStatus.LockedOut, user.Id);
        }

        if (!await _userManager.CheckPasswordAsync(user, password))
        {
            await _userManager.AccessFailedAsync(user);
            return await _userManager.IsLockedOutAsync(user)
                ? new CredentialCheck(CredentialStatus.LockedOut, user.Id, LockoutStarted: true)
                : new CredentialCheck(CredentialStatus.Invalid, user.Id);
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        return user.IsDisabled
            ? new CredentialCheck(CredentialStatus.Disabled, user.Id)
            : new CredentialCheck(CredentialStatus.Success, user.Id);
    }

    public async Task<AccountInfo?> GetAccountAsync(string userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var user = await _userManager.FindByIdAsync(userId);
        return user is null ? null : await ToAccountInfoAsync(user);
    }

    public async Task<AccountInfo?> FindStaffByContactAsync(
        string? normalizedEmail, string? normalizedPhone, CancellationToken cancellationToken)
    {
        if (normalizedEmail is null && normalizedPhone is null)
        {
            return null;
        }

        var user = await StaffByContact(normalizedEmail, normalizedPhone).FirstOrDefaultAsync(cancellationToken);
        return user is null ? null : await ToAccountInfoAsync(user);
    }

    public async Task<IReadOnlyDictionary<string, AccountSummary>> GetSummariesAsync(
        IReadOnlyCollection<string> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<string, AccountSummary>();
        }

        return await _context.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new AccountSummary(u.Id, u.FullName, u.Email, u.PhoneNumber))
            .ToDictionaryAsync(a => a.Id, cancellationToken);
    }

    public async Task<string> CreatePasswordResetTokenAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId)
                   ?? throw new InvalidOperationException("Unknown user.");
        return await _userManager.GeneratePasswordResetTokenAsync(user);
    }

    public async Task<PasswordResetResult> ResetPasswordWithTokenAsync(string userId, string token, string newPassword)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null || user.Kind == UserKind.Customer)
        {
            return PasswordResetResult.Invalid;
        }

        // Checks the token (1 hour, single use: it dies when the security stamp changes), then the password rules.
        return await FinishResetAsync(user, await _userManager.ResetPasswordAsync(user, token, newPassword));
    }

    public async Task<PasswordResetResult> ResetPasswordAfterCodeCheckAsync(string userId, string newPassword)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return PasswordResetResult.Invalid;
        }

        // The SMS code was already verified by the caller: a fresh Identity token is used internally.
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        return await FinishResetAsync(user, await _userManager.ResetPasswordAsync(user, token, newPassword));
    }

    private async Task<PasswordResetResult> FinishResetAsync(ApplicationUser user, IdentityResult result)
    {
        if (result.Succeeded)
        {
            // The rightful owner proved control of the email/phone: unlock the account.
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            return PasswordResetResult.Ok;
        }

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
        {
            return PasswordResetResult.Invalid;
        }

        return PasswordResetResult.Weak([.. result.Errors.Select(e => e.Description)]);
    }

    private async Task<AccountInfo> ToAccountInfoAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return new AccountInfo(user.Id, user.FullName, user.Email, user.PhoneNumber, user.Kind, user.IsDisabled, [.. roles]);
    }
}
