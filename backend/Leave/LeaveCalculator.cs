namespace Leave.Api.Leave;

/// <summary>Separates calendar arithmetic from persistence and the current clock (README D43).</summary>
public static class LeaveCalculator
{
    /// <summary>
    /// Counts working days between the inclusive bounds without changing calendar occupancy.
    /// </summary>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="holidays">Calendar dates to exclude. Duplicates and dates outside the range have no effect.</param>
    /// <returns>The charge in whole days, or zero for reversed bounds or no working days.</returns>
    public static int CountWorkingDays(DateOnly start, DateOnly end, IEnumerable<DateOnly> holidays)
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

        // Weekend dates have already been excluded, including festivals with a separate Monday holiday.
        return workingDays - holidays.Distinct().Count(date => date >= start && date <= end &&
            date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));
    }

    /// <summary>Charges a half only when its single date is a verified working day.</summary>
    /// <param name="start">The first requested date.</param>
    /// <param name="end">The last requested date, inclusive.</param>
    /// <param name="part">The logical period, without working-hour assumptions.</param>
    /// <param name="holidays">Verified exclusions for the requested year.</param>
    /// <returns>The decimal charge, or zero for an ineligible period.</returns>
    public static decimal Duration(DateOnly start, DateOnly end, Data.LeaveDayPart part,
        IEnumerable<DateOnly> holidays)
    {
        var days = CountWorkingDays(start, end, holidays);
        return part switch
        {
            Data.LeaveDayPart.FullDay => days,
            Data.LeaveDayPart.Morning or Data.LeaveDayPart.Afternoon when start == end && days == 1 => 0.5m,
            _ => 0m
        };
    }

    // Keep this predicate translatable: EF uses it for the active-overlap check.
    /// <summary>
    /// Builds the inclusive calendar overlap test (README D41). The caller restricts ownership and active
    /// states.
    /// </summary>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="part">Only opposite single-date halves may share an occupied date.</param>
    /// <returns>A query expression that also detects a shared weekend date, even though weekends cost no days.</returns>
    public static System.Linq.Expressions.Expression<Func<Data.LeaveRequest, bool>> Intersects(
        DateOnly start, DateOnly end, Data.LeaveDayPart part = Data.LeaveDayPart.FullDay) =>
        request => request.StartDate <= end && request.EndDate >= start &&
            (part == Data.LeaveDayPart.FullDay || request.DayPart == Data.LeaveDayPart.FullDay || request.DayPart == part);
}
