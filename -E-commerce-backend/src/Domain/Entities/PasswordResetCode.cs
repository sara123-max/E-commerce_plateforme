using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Domain.Constants;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A 6-digit SMS code to reset the password of a phone-only account (D17). Platform-level.
/// Only a keyed hash is stored. 10 minutes, 5 attempts, single use; a new code invalidates the previous ones.
/// </summary>
public class PasswordResetCode : BaseEntity
{
    // Required by EF Core.
    private PasswordResetCode()
    {
    }

    public string UserId { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }

    /// <summary>Set when the code is used OR replaced by a newer one.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    public int RemainingAttempts => Math.Max(0, PasswordResetPolicy.MaxCodeAttempts - FailedAttempts);

    public static PasswordResetCode Create(string userId, string codeHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        return new PasswordResetCode
        {
            UserId = userId,
            CodeHash = codeHash,
            CreatedAt = now,
            ExpiresAt = now + PasswordResetPolicy.CodeLifetime,
        };
    }

    /// <summary>False during the 60-second cooldown after this code was sent.</summary>
    public bool AllowsNewCode(DateTimeOffset now) => now >= CreatedAt + PasswordResetPolicy.ResendCooldown;

    /// <summary>Replaced by a newer code: it can no longer be used.</summary>
    public void Invalidate(DateTimeOffset now) => UsedAt ??= now;

    public CodeCheckResult Verify(string codeHash, DateTimeOffset now)
    {
        if (UsedAt is not null)
        {
            return CodeCheckResult.AlreadyUsed;
        }

        if (FailedAttempts >= PasswordResetPolicy.MaxCodeAttempts)
        {
            return CodeCheckResult.TooManyAttempts;
        }

        if (now >= ExpiresAt)
        {
            return CodeCheckResult.Expired;
        }

        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(CodeHash), Encoding.ASCII.GetBytes(codeHash)))
        {
            FailedAttempts++;
            return CodeCheckResult.WrongCode;
        }

        UsedAt = now;
        return CodeCheckResult.Verified;
    }
}
