using Microsoft.AspNetCore.Identity;

namespace Leave.Api.Data;

internal static class DatabaseSeed
{
    private static readonly (string Code, string Name)[] LeaveTypes =
    [
        ("Annual", "Annual leave"),
        ("Sick", "Sick leave")
    ];

    private static readonly (string Email, string Name, UserRole Role)[] DemoAccounts =
    [
        ("employee1@example.test", "Demo Employee 1", UserRole.Employee),
        ("employee2@example.test", "Demo Employee 2", UserRole.Employee),
        ("manager@example.test", "Demo Manager", UserRole.Manager)
    ];

    public static void Seed(AppDbContext database, string? demoPassword)
    {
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
