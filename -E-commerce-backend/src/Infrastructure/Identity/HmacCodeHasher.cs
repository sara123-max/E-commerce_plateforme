using System.Security.Cryptography;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>
/// HMAC-SHA256 of short codes with a key derived from the server secret (Jwt:SigningKey, separated by a
/// purpose label so the two uses never share the same key). Without the key, a leaked hash is useless.
/// </summary>
public sealed class HmacCodeHasher : ICodeHasher
{
    private readonly byte[] _key;

    public HmacCodeHasher(IOptions<JwtOptions> options)
    {
        _key = SHA256.HashData(Encoding.UTF8.GetBytes("tunishop:verification-codes:" + options.Value.SigningKey));
    }

    public string Hash(string code, string salt) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(salt + ":" + code.Trim())));
}
