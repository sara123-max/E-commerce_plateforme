namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Hashes SHORT codes (6 digits) with a server-side secret key (HMAC-SHA256) and a per-request salt:
/// a plain hash of a 6-digit code could be reversed in seconds if the database leaked.
/// </summary>
public interface ICodeHasher
{
    string Hash(string code, string salt);
}
