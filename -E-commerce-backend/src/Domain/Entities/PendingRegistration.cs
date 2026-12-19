using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// A merchant sign-up in progress (steps 1–2, decision D18). Platform-level, not tenant-owned.
/// It stores only HASHES (password hash from ASP.NET Identity, keyed hash of the code, hash of the
/// step-3 ticket). The real account, shop, Owner membership and trial are created at step 3.
/// </summary>
public class PendingRegistration : BaseEntity
{
    // Required by EF Core.
    private PendingRegistration()
    {
    }

    /// <summary>Random public identifier sent to the browser (the int Id is never exposed).</summary>
    public Guid PublicId { get; private set; }

    public VerificationChannel Channel { get; private set; }

    /// <summary>Normalised email (lower-case) when the merchant signs up with an email.</summary>
    public string? Email { get; private set; }

    /// <summary>E.164 phone number when the merchant signs up with a phone.</summary>
    public string? Phone { get; private set; }

    public string PasswordHash { get; private set; } = string.Empty;

    public string? CodeHash { get; private set; }
    public DateTimeOffset? CodeExpiresAt { get; private set; }
    public DateTimeOffset LastCodeSentAt { get; private set; }
    public int CodesSent { get; private set; }
    public int FailedAttempts { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }
    public string? TicketHash { get; private set; }
    public DateTimeOffset? TicketExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public string Destination => Channel == VerificationChannel.Email ? Email! : Phone!;

    public int RemainingAttempts => Math.Max(0, RegistrationPolicy.MaxCodeAttempts - FailedAttempts);

    public DateTimeOffset ResendAvailableAt => LastCodeSentAt + RegistrationPolicy.ResendCooldown;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public static PendingRegistration Start(
        Guid publicId, string? email, string? phone, string passwordHash, string codeHash, DateTimeOffset now)
    {
        if ((email is null) == (phone is null))
        {
            throw new DomainException("Indiquez soit une adresse e-mail, soit un numéro de téléphone.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        var registration = new PendingRegistration
        {
            PublicId = publicId,
            Email = email,
            Phone = phone,
            Channel = email is not null ? VerificationChannel.Email : VerificationChannel.Sms,
            PasswordHash = passwordHash,
            CreatedAt = now,
            ExpiresAt = now + RegistrationPolicy.RegistrationLifetime,
        };

        registration.SetCode(codeHash, now);
        return registration;
    }

    /// <summary>The same contact submits step 1 again (new password, lost code...). Cooldown and limits still apply.</summary>
    public void Restart(string passwordHash, string codeHash, DateTimeOffset now)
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

        PasswordHash = passwordHash;
        VerifiedAt = null;
        TicketHash = null;
        TicketExpiresAt = null;
        SetCode(codeHash, now);
    }

    public void ResendCode(string codeHash, DateTimeOffset now)
    {
        EnsureNotCompleted();
        EnsureNotExpired(now);

        if (VerifiedAt is not null)
        {
            throw new DomainException("Ce compte est déjà vérifié.");
        }

        EnsureCanSendCode(now);
        SetCode(codeHash, now);
    }

    /// <summary>Checks a code (its keyed hash). A code works once; 5 wrong codes invalidate it.</summary>
    public CodeCheckResult VerifyCode(string codeHash, DateTimeOffset now)
    {
        EnsureNotCompleted();
        EnsureNotExpired(now);

        if (VerifiedAt is not null)
        {
            return CodeCheckResult.AlreadyUsed;
        }

        if (CodeHash is null || FailedAttempts >= RegistrationPolicy.MaxCodeAttempts)
        {
            return CodeCheckResult.TooManyAttempts;
        }

        if (now >= CodeExpiresAt)
        {
            return CodeCheckResult.Expired;
        }

        if (!HashesEqual(CodeHash, codeHash))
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
        VerifiedAt = now;
        return CodeCheckResult.Verified;
    }

    /// <summary>Stores the hash of the single-use ticket that authorises step 3.</summary>
    public void IssueTicket(string ticketHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ticketHash);

        if (VerifiedAt is null)
        {
            throw new DomainException("Le compte doit d'abord être vérifié.");
        }

        TicketHash = ticketHash;
        TicketExpiresAt = now + RegistrationPolicy.TicketLifetime;
    }

    public bool HasValidTicket(string ticketHash, DateTimeOffset now) =>
        CompletedAt is null
        && VerifiedAt is not null
        && TicketHash is not null
        && TicketExpiresAt > now
        && HashesEqual(TicketHash, ticketHash);

    /// <summary>Step 3 done: the account exists now; the sign-up keeps no secret.</summary>
    public void Complete(DateTimeOffset now)
    {
        EnsureNotCompleted();

        if (VerifiedAt is null)
        {
            throw new DomainException("Le compte doit d'abord être vérifié.");
        }

        CompletedAt = now;
        TicketHash = null;
        TicketExpiresAt = null;
        PasswordHash = string.Empty;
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

    private static bool HashesEqual(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}
