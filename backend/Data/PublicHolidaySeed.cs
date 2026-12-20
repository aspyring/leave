namespace Leave.Api.Data;

/// <summary>Signals a reference mismatch without exposing database content in diagnostics.</summary>
internal sealed class HolidayConflict() : Exception("Public holiday calendar differs from the reviewed reference.");

/// <summary>The reviewed reference for seeding and checking the two assessment calendars.</summary>
/// <remarks>
/// See the README for General Notices 611 and 1088 and the October communiqué. The additional
/// Mondays have descriptive labels, not new festival names. Correct dates by reviewed migration,
/// never by changing a saved request or silently replacing a conflicting row at startup.
/// </remarks>
internal static class PublicHolidaySeed
{
    /// <summary>The published date remains subject to confirmation by moon sighting.</summary>
    internal static readonly DateOnly ProvisionalEid = new(2027, 3, 10);

    /// <summary>One entry per date. Duplicate keys fail rather than hiding a second observance.</summary>
    internal static readonly IReadOnlyDictionary<DateOnly, string> Calendar = new Dictionary<DateOnly, string>
    {
        { new(2026, 1, 1), "New Year" },
        { new(2026, 1, 2), "New Year" },
        { new(2026, 2, 1), "Abolition of Slavery; Thaipoosam Cavadee" },
        { new(2026, 2, 15), "Maha Shivaratree" },
        { new(2026, 2, 17), "Chinese Spring Festival" },
        { new(2026, 3, 12), "Independence Day and Republic Day" },
        { new(2026, 3, 19), "Ugaadi" },
        { new(2026, 3, 21), "Eid-Ul-Fitr" },
        { new(2026, 5, 1), "Labour Day" },
        { new(2026, 8, 15), "Assumption of the Blessed Virgin Mary" },
        { new(2026, 9, 15), "Ganesh Chaturthi" },
        { new(2026, 11, 2), "Arrival of Indentured Labourers" },
        { new(2026, 11, 8), "Divali" },
        { new(2026, 11, 9), "Public holiday following Divali" },
        { new(2026, 12, 25), "Christmas" },
        { new(2027, 1, 1), "New Year" },
        { new(2027, 1, 2), "New Year" },
        { new(2027, 1, 22), "Thaipoosam Cavadee" },
        { new(2027, 2, 1), "Abolition of Slavery" },
        { new(2027, 2, 6), "Chinese Spring Festival" },
        { new(2027, 3, 6), "Maha Shivaratree" },
        { ProvisionalEid, "Eid-Ul-Fitr" },
        { new(2027, 3, 12), "Independence Day and Republic Day" },
        { new(2027, 4, 7), "Ougadi" },
        { new(2027, 5, 1), "Labour Day" },
        { new(2027, 9, 5), "Ganesh Chaturthi" },
        { new(2027, 9, 6), "Public holiday following Ganesh Chaturthi" },
        { new(2027, 10, 29), "Divali" },
        { new(2027, 11, 1), "All Saints Day" },
        { new(2027, 11, 2), "Arrival of Indentured Labourers" },
        { new(2027, 12, 25), "Christmas" },
    };

    /// <summary>Stages missing rows under the migration lock; the shared seed saves them once.</summary>
    /// <param name="database">The migration context, before balance reconciliation.</param>
    /// <exception cref="HolidayConflict">An existing date or name needs investigation.</exception>
    internal static void AddMissing(AppDbContext database)
    {
        var stored = database.PublicHolidays.ToDictionary(row => row.HolidayDate, row => row.Name);
        if (stored.Any(row => !Calendar.TryGetValue(row.Key, out var name) || name != row.Value))
            throw new HolidayConflict();

        foreach (var (date, name) in Calendar)
        {
            if (!stored.ContainsKey(date))
                database.PublicHolidays.Add(new PublicHoliday { HolidayDate = date, Name = name });
        }
    }
}
