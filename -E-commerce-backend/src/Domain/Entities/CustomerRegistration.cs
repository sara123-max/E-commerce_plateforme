using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A customer sign-up in progress on a shop's storefront (US-074, same rules as the merchant sign-up, D18).
/// Tenant-owned: a sign-up started on shop A can only be finished on shop A. It stores only HASHES (password
/// hash from ASP.NET Identity, keyed hash of the 6-digit code). The login account and the <see cref="Customer"/>
/// are created only when the code is verified, in one transaction.
/// </summary>
public class CustomerRegistration : BaseTenantEntity
{
    // Required by EF Core.
    private CustomerRegistration()
    {
    }

    /// <summary>Random public identifier sent to the browser (the int Id is never exposed).</summary>
    public Guid PublicId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public VerificationChannel Channel { get; private set; }

    /// <summary>Normalised email (lower-case) when the customer signs up with an email.</summary>
    public string? Email { get; private set; }

    /// <summary>E.164 phone number when the customer signs up with a phone.</summary>
    public string? Phone { get; private set; }

    public string PasswordHash { get; private set; } = string.Empty;

    public string? CodeHash { get; private set; }
    public DateTimeOffset? CodeExpiresAt { get; private set; }
    public DateTimeOffset LastCodeSentAt { get; private set; }
    public int CodesSent { get; private set; }
    public int FailedAttempts { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public string Destination => Channel == VerificationChannel.Email ? Email! : Phone!;

    public int RemainingAttempts => Math.Max(0, RegistrationPolicy.MaxCodeAttempts - FailedAttempts);

    public DateTimeOffset ResendAvailableAt => LastCodeSentAt + RegistrationPolicy.ResendCooldown;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public static CustomerRegistration Start(
        Guid publicId, string fullName, string? email, string? phone, string passwordHash, string codeHash, DateTimeOffset now)
    {
        if ((email is null) == (phone is null))
        {
            throw new DomainException("Indiquez soit une adresse e-mail, soit un numéro de téléphone.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        var registration = new CustomerRegistration
        {
            PublicId = publicId,
            Email = email,
            Phone = phone,
            Channel = email is not null ? VerificationChannel.Email : VerificationChannel.Sms,
            PasswordHash = passwordHash,
            CreatedAt = now,
            ExpiresAt = now + RegistrationPolicy.RegistrationLifetime,
        };

        registration.Rename(fullName);
        registration.SetCode(codeHash, now);
        return registration;
    }

    /// <summary>The same contact signs up again (lost code, new password…): cooldown and limits still apply.</summary>
    public void Restart(string fullName, string passwordHash, string codeHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        EnsureNotCompleted();

        if (IsExpired(now))
        {
            // Abandoned sign-up: a fresh 24-hour window starts.
            CodesSent = 0;
            ExpiresAt = now + RegistrationPolicy.RegistrationLifetime;
        }
        else
        {
            EnsureCanSendCode(now);
        }

        Rename(fullName);
        PasswordHash = passwordHash;
        SetCode(codeHash, now);
    }

    public void ResendCode(string codeHash, DateTimeOffset now)
    {
        EnsureNotCompleted();
        EnsureNotExpired(now);
        EnsureCanSendCode(now);
        SetCode(codeHash, now);
    }

    /// <summary>Checks a code (its keyed hash). A code works once; 5 wrong codes invalidate it.</summary>
    public CodeCheckResult VerifyCode(string codeHash, DateTimeOffset now)
    {
        EnsureNotCompleted();
        EnsureNotExpired(now);

        if (CodeHash is null || FailedAttempts >= RegistrationPolicy.MaxCodeAttempts)
        {
            return CodeCheckResult.TooManyAttempts;
        }

        if (now >= CodeExpiresAt)
        {
            return CodeCheckResult.Expired;
        }

        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(CodeHash), Encoding.ASCII.GetBytes(codeHash)))
        {
            FailedAttempts++;
            if (FailedAttempts >= RegistrationPolicy.MaxCodeAttempts)
            {
                CodeHash = null;
                CodeExpiresAt = null;
            }

            return CodeCheckResult.WrongCode;
        }

        CodeHash = null;
        CodeExpiresAt = null;
        return CodeCheckResult.Verified;
    }

    /// <summary>The account exists now: the sign-up keeps no secret.</summary>
    public void Complete(DateTimeOffset now)
    {
        EnsureNotCompleted();
        CompletedAt = now;
        PasswordHash = string.Empty;
        CodeHash = null;
        CodeExpiresAt = null;
    }

    private void Rename(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Le nom complet est obligatoire.");
        }

        var trimmed = fullName.Trim();
        FullName = trimmed.Length > Customer.FullNameMaxLength ? trimmed[..Customer.FullNameMaxLength] : trimmed;
    }

    private void SetCode(string codeHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        CodeHash = codeHash;
        CodeExpiresAt = now + RegistrationPolicy.CodeLifetime;
        LastCodeSentAt = now;
        CodesSent++;
        FailedAttempts = 0;
    }

    private void EnsureCanSendCode(DateTimeOffset now)
    {
        if (now < ResendAvailableAt)
        {
            throw new DomainException("Veuillez patienter avant de demander un nouveau code.");
        }

        if (CodesSent >= RegistrationPolicy.MaxCodesSent)
        {
            throw new DomainException("Trop de codes envoyés. Réessayez dans 24 heures.");
        }
    }

    private void EnsureNotCompleted()
    {
        if (CompletedAt is not null)
        {
            throw new DomainException("Cette inscription est déjà terminée.");
        }
    }

    private void EnsureNotExpired(DateTimeOffset now)
    {
        if (IsExpired(now))
        {
            throw new DomainException("Cette inscription a expiré. Veuillez recommencer.");
        }
    }
}
