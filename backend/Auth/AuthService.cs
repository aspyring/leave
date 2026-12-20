using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Auth;

/// <summary>Verifies credentials and rechecks account details when a browser restores its session.</summary>
/// <param name="database">The scoped context shared by the operation.</param>
/// <param name="hasher">The Identity password hasher used for stored credentials.</param>
/// <param name="dummy">A synthetic verifier for unknown addresses.</param>
public sealed class AuthService(AppDbContext database, IPasswordHasher<User> hasher, DummyPasswordHash dummy)
{
    /// <summary>Verifies a stored password hash without tracking the account for a later unconditional update.</summary>
    /// <remarks>
    /// An unknown address incurs verification work too, but can never authenticate. A successful verification
    /// may request a stronger hash. Only replace the hash that was actually verified.
    /// </remarks>
    /// <param name="email">The trimmed, lower-case sign-in address.</param>
    /// <param name="password">The unmodified password supplied for this attempt.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The detached account for token issuance, or null on failure, including a lost hash upgrade race.</returns>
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

    /// <summary>
    /// Reads a fresh account projection so a missing account or changed role cannot restore an obsolete
    /// dashboard.
    /// </summary>
    /// <param name="userId">The validated token subject.</param>
    /// <param name="tokenRole">The role claimed at sign-in.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>The safe account details, or null if the signed identity no longer matches.</returns>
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
