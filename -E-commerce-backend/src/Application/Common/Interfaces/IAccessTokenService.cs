namespace CleanArchitecture.Application.Common.Interfaces;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Issues short-lived JWT access tokens (about 15 minutes).</summary>
public interface IAccessTokenService
{
    /// <param name="userId">Identity user id (the "sub" claim).</param>
    /// <param name="storeId">
    /// The shop of the session, taken from a membership verified by the SERVER (never from the request).
    /// Null for platform accounts (Super Admin). Each request re-checks it against the database.
    /// </param>
    /// <param name="platformRoles">Platform roles only (e.g. SuperAdmin). Shop roles are never put in the token.</param>
    AccessToken Create(string userId, int? storeId, IReadOnlyCollection<string> platformRoles);
}
