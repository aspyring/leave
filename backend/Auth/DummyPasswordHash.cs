using System.Security.Cryptography;
using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Leave.Api.Auth;

// Match normal verification work for unknown emails without storing a dummy account.
/// <summary>
/// Provides a process-wide synthetic verifier to reduce timing differences between unknown accounts and
/// wrong passwords.
/// </summary>
/// <param name="hasher">The Identity password hasher used for stored credentials.</param>
public sealed class DummyPasswordHash(IPasswordHasher<User> hasher)
{
    /// <summary>The transient account used only for verification work, never as a sign-in result.</summary>
    internal User User { get; } = CreateUser(hasher);

    /// <summary>Hashes a random secret once rather than doing extra hashing on each failed lookup.</summary>
    /// <param name="hasher">The Identity password hasher used for stored credentials.</param>
    /// <returns>An unpersisted account whose original secret is discarded.</returns>
    private static User CreateUser(IPasswordHasher<User> hasher)
    {
        var user = new User { Email = "", DisplayName = "", PasswordHash = "" };
        user.PasswordHash = hasher.HashPassword(user, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        return user;
    }
}
