using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Auth;

public sealed class AuthService(AppDbContext database, IPasswordHasher<User> hasher, DummyPasswordHash dummy)
{
    public async Task<User?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await database.Users.AsNoTracking().SingleOrDefaultAsync(
            account => account.Email == email, cancellationToken);
        var candidate = user ?? dummy.User;
        var verification = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, password);
        if (user is null || verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var upgradedHash = hasher.HashPassword(user, password);
            // Never overwrite a credential changed after the lookup.
            var updated = await database.Users
                .Where(account => account.Id == user.Id && account.PasswordHash == user.PasswordHash)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.PasswordHash, upgradedHash),
                    cancellationToken);
            if (updated == 0)
            {
                return null;
            }
        }

        return user;
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(long userId, string? tokenRole,
        CancellationToken cancellationToken)
    {
        var user = await database.Users.AsNoTracking().Where(account => account.Id == userId)
            .Select(account => new { account.Id, account.Email, account.DisplayName, account.Role })
            .SingleOrDefaultAsync(cancellationToken);
        return user is not null && user.Role.ToString() == tokenRole
            ? new CurrentUserResponse(user.Id, user.DisplayName, user.Email, tokenRole)
            : null;
    }
}
