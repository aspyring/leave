using System.Security.Cryptography;
using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace Leave.Api.Auth;

// Match normal verification work for unknown emails without storing a dummy account.
public sealed class DummyPasswordHash(IPasswordHasher<User> hasher)
{
    internal User User { get; } = CreateUser(hasher);

    private static User CreateUser(IPasswordHasher<User> hasher)
    {
        var user = new User { Email = "", DisplayName = "", PasswordHash = "" };
        user.PasswordHash = hasher.HashPassword(user, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        return user;
    }
}
