namespace Leave.Api.Data;

/// <summary>One Mauritius calendar date, even when two observances coincide.</summary>
public sealed class PublicHoliday
{
    /// <summary>The local date, not an instant to convert between time zones.</summary>
    public DateOnly HolidayDate { get; init; }

    /// <summary>The published names or a descriptive label for an additional day.</summary>
    public required string Name { get; init; }
}
