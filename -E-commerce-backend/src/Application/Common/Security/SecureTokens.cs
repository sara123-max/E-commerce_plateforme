using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Common.Security;

/// <summary>
/// Cryptographically secure random values and their hashes (refresh tokens, tickets, codes).
/// Moved from Infrastructure in Phase 2.2: the sign-up use cases need it and it only uses the .NET library.
/// </summary>
public static class SecureTokens
{
    /// <summary>A URL-safe random token (32 bytes = 256 bits by default).</summary>
    public static string NewToken(int byteCount = 32) => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(byteCount));

    /// <summary>A random numeric code, e.g. "042917" for 6 digits (leading zeros kept).</summary>
    public static string NewNumericCode(int digits = 6)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 4);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 9);

        var max = (int)Math.Pow(10, digits);
        return RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', digits), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// SHA-256 hash (64 hex characters) of a HIGH-ENTROPY value (random token). Only the hash is stored.
    /// Short codes use <see cref="Interfaces.ICodeHasher"/> instead (keyed hash).
    /// </summary>
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Compares two hashes in constant time (no timing leak).</summary>
    public static bool HashesEqual(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}
