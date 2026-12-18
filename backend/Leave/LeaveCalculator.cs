namespace Leave.Api.Leave;

public static class LeaveCalculator
{
    public static int CountWorkingDays(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            return 0;
        }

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
    public static System.Linq.Expressions.Expression<Func<Data.LeaveRequest, bool>> Intersects(
        DateOnly start, DateOnly end) =>
        request => request.StartDate <= end && request.EndDate >= start;
}
