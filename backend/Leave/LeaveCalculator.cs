namespace Leave.Api.Leave;

/// <summary>Separates calendar arithmetic from persistence and the current clock (README D43).</summary>
public static class LeaveCalculator
{
    /// <summary>
    /// Counts weekdays from <paramref name="start"/> through <paramref name="end"/>, including
    /// public holidays that fall on weekdays.
    /// </summary>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <returns>The number of weekdays, or zero for a reversed range or one without weekdays.</returns>
    public static int CountWorkingDays(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            return 0;
        }

        // Every complete week contributes five days. The remainder starts on the original weekday, so no date
        // arithmetic needs to advance beyond the last representable date.
        var length = end.DayNumber - start.DayNumber + 1;
        var workingDays = length / 7 * 5;
        for (var offset = 0; offset < length % 7; offset++)
        {
            var weekday = (DayOfWeek)(((int)start.DayOfWeek + offset) % 7);
            if (weekday is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                workingDays++;
            }
        }

        return workingDays;
    }

    // Keep this predicate translatable: EF uses it for the active-overlap check.
    /// <summary>
    /// Builds the inclusive calendar overlap test (README D41). The caller restricts ownership and active
    /// states.
    /// </summary>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <returns>A query expression that also detects a shared weekend date, even though weekends cost no days.</returns>
    public static System.Linq.Expressions.Expression<Func<Data.LeaveRequest, bool>> Intersects(
        DateOnly start, DateOnly end) =>
        request => request.StartDate <= end && request.EndDate >= start;
}
