namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>ASP.NET Identity password rules and hashing, usable before the account exists (sign-up step 1).</summary>
public interface IPasswordService
{
    /// <summary>Error messages (French) for a password that breaks the rules; empty when it is strong enough.</summary>
    Task<IReadOnlyList<string>> ValidateAsync(string password);

    /// <summary>Identity's salted, slow hash (PBKDF2). The password itself is never stored.</summary>
    string Hash(string password);
}
