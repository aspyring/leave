using Microsoft.AspNetCore.Identity;

namespace Leave.Api.Data;

/// <summary>
/// Adds missing reference data and optional local accounts during migration. Reconciliation runs separately
/// after seeding.
/// </summary>
internal static class DatabaseSeed
{
    /// <summary>The stable category codes and initial labels expected by the assessment.</summary>
    private static readonly (string Code, string Name)[] LeaveTypes =
    [
        ("Annual", "Annual leave"),
        ("Sick", "Sick leave")
    ];

    /// <summary>Synthetic identities matched by email so a restart does not duplicate accounts.</summary>
    private static readonly (string Email, string Name, UserRole Role)[] DemoAccounts =
    [
        ("employee1@example.test", "Demo Employee 1", UserRole.Employee),
        ("employee2@example.test", "Demo Employee 2", UserRole.Employee),
        ("manager@example.test", "Demo Manager", UserRole.Manager)
    ];

    /// <summary>Saves missing holidays, categories and optional demo accounts without resetting existing records.</summary>
    /// <param name="database">The scoped context shared by the operation.</param>
    /// <param name="demoPassword">The local seed secret, or null or empty to skip demo users.</param>
    public static void Seed(AppDbContext database, string? demoPassword)
    {
        PublicHolidaySeed.AddMissing(database);
        var typeCodes = LeaveTypes.Select(type => type.Code).ToArray();
        var existingCodes = database.LeaveTypes
            .Where(type => typeCodes.Contains(type.Code))
            .Select(type => type.Code)
            .ToHashSet();

        foreach (var (code, name) in LeaveTypes)
        {
            if (!existingCodes.Contains(code))
            {
                database.LeaveTypes.Add(new LeaveType { Code = code, DisplayName = name });
            }
        }

        if (!string.IsNullOrEmpty(demoPassword))
        {
            AddMissingDemoAccounts(database, demoPassword);
        }

        database.SaveChanges();
    }

    /// <summary>
    /// Stages new accounts only. Hash each password separately so accounts do not share a stored verifier.
    /// </summary>
    /// <param name="database">The scoped context shared by the operation.</param>
    /// <param name="password">The initial password for missing users. Changing it does not rotate existing credentials.</param>
    private static void AddMissingDemoAccounts(AppDbContext database, string password)
    {
        var demoEmails = DemoAccounts.Select(account => account.Email).ToArray();
        var existingEmails = database.Users
            .Where(user => demoEmails.Contains(user.Email))
            .Select(user => user.Email)
            .ToHashSet();
        var hasher = new PasswordHasher<User>();

        foreach (var (email, name, role) in DemoAccounts)
        {
            if (existingEmails.Contains(email))
            {
                continue;
            }

            var user = new User { Email = email, DisplayName = name, Role = role, PasswordHash = "" };
            user.PasswordHash = hasher.HashPassword(user, password);
            database.Users.Add(user);
        }
    }
}
