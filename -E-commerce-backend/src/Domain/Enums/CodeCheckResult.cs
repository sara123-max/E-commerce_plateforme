namespace CleanArchitecture.Domain.Enums;

/// <summary>Outcome of checking a 6-digit verification code.</summary>
public enum CodeCheckResult
{
    Verified = 1,
    WrongCode = 2,
    Expired = 3,
    TooManyAttempts = 4,
    AlreadyUsed = 5
}
