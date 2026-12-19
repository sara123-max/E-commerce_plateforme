namespace CleanArchitecture.Domain.Enums;

/// <summary>How a verification code is delivered (sign-up, password reset of phone-only accounts).</summary>
public enum VerificationChannel
{
    Email = 1,
    Sms = 2
}
