using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Leave.Api.Tests;

/// <summary>Checks the real PostgreSQL calendar independently of the seeding code.</summary>
public sealed class PublicHolidaySchemaTests : ApiFixture
{
    /// <summary>Compares both years with the notices, then exercises a missing date and an unchanged restart.</summary>
    [Fact]
    public async Task SeedsReviewedDatesOnceAndRestoresMissingDates()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var original = await db.PublicHolidays.AsNoTracking().OrderBy(h => h.HolidayDate).ToArrayAsync();
        Assert.Equal("0101 0102 0201 0215 0217 0312 0319 0321 0501 0815 0915 1102 1108 1109 1225",
            Dates(original, 2026));
        Assert.Equal("0101 0102 0122 0201 0206 0306 0310 0312 0407 0501 0905 0906 1029 1101 1102 1225",
            Dates(original, 2027));
        Assert.Equal(31, original.Length);
        Assert.Equal("Abolition of Slavery; Thaipoosam Cavadee", original[2].Name);
        Assert.Equal("Ganesh Chaturthi", original[10].Name);
        Assert.Equal("Eid-Ul-Fitr", original[21].Name);
        Assert.Equal(1, await db.PublicHolidays.Where(h => h.HolidayDate == new DateOnly(2026, 11, 9))
            .ExecuteDeleteAsync());

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var restart = Factory.WithWebHostBuilder(_ => { });
            using var client = restart.CreateClient();
            var stored = await db.PublicHolidays.AsNoTracking().OrderBy(h => h.HolidayDate).ToArrayAsync();
            Assert.Equal(original.Select(h => (h.HolidayDate, h.Name)), stored.Select(h => (h.HolidayDate, h.Name)));
        }
    }

    /// <summary>Formats the ordered month and day pairs for direct comparison with each notice.</summary>
    /// <param name="rows">Rows read independently from PostgreSQL.</param>
    /// <param name="year">The calendar year to compare.</param>
    /// <returns>Space-separated four-digit month and day pairs.</returns>
    private static string Dates(PublicHoliday[] rows, int year) =>
        string.Join(" ", rows.Where(h => h.HolidayDate.Year == year)
            .Select(h => h.HolidayDate.ToString("MMdd", System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Bypasses the application to verify the date key and mandatory non-blank name.</summary>
    [Fact]
    public async Task DatabaseRejectsDuplicateOrUnnamedDates()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (date, name, state) in new[]
        {
            (new DateOnly(2027, 1, 1), "Duplicate", PostgresErrorCodes.UniqueViolation),
            (new DateOnly(2027, 1, 4), " \t", PostgresErrorCodes.CheckViolation),
            (new DateOnly(2027, 1, 4), (string?)null, PostgresErrorCodes.NotNullViolation)
        })
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO public_holidays VALUES ({date}, {name})"));
            Assert.Equal(state, failure.SqlState);
        }
    }

    /// <summary>A discrepancy requires review, not an automatic overwrite of reference data.</summary>
    [Fact]
    public async Task RestartRefusesAnUnexpectedName()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("UPDATE public_holidays SET name = 'Conflict' WHERE holiday_date = '2027-01-01'");
        await using var restart = Factory.WithWebHostBuilder(_ => { });
        var error = Assert.ThrowsAny<Exception>(() => restart.CreateClient());
        Assert.Contains("Public holiday calendar", error.Message);
        Assert.Single(await db.PublicHolidays.Where(h => h.Name == "Conflict").ToListAsync());
    }
}
