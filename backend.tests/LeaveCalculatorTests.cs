using Leave.Api.Data;
using Leave.Api.Leave;

namespace Leave.Api.Tests;

/// <summary>Isolates calendar arithmetic from allocation years, the current date and persistence.</summary>
public sealed class LeaveCalculatorTests
{
    /// <summary>Checks inclusive weekday totals across weekend, complete-week and reversed ranges.</summary>
    /// <param name="start">The first day number in February 2027.</param>
    /// <param name="end">The last day number in February 2027.</param>
    /// <param name="expected">The independently specified result for these bounds.</param>
    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 5, 5)]
    [InlineData(5, 8, 2)]
    [InlineData(6, 7, 0)]
    [InlineData(5, 7, 1)]
    [InlineData(6, 8, 1)]
    [InlineData(5, 15, 7)]
    [InlineData(8, 5, 0)]
    public void CountsInclusiveWorkingDays(int start, int end, int expected) =>
        Assert.Equal(expected, LeaveCalculator.CountWorkingDays(new(2027, 2, start), new(2027, 2, end), []));

    /// <summary>Checks both endpoints, repeated dates, a Sunday and its separately observed Monday.</summary>
    /// <param name="start">First September 2027 date.</param>
    /// <param name="end">Last September 2027 date.</param>
    /// <param name="expected">Weekdays remaining after the exclusions.</param>
    [Theory]
    [InlineData(6, 6, 0)]
    [InlineData(5, 7, 1)]
    [InlineData(3, 6, 1)]
    [InlineData(3, 7, 2)]
    [InlineData(4, 5, 0)]
    [InlineData(7, 8, 2)]
    public void ExcludesEachWeekdayHolidayOnce(int start, int end, int expected) =>
        Assert.Equal(expected, LeaveCalculator.CountWorkingDays(new(2027, 9, start), new(2027, 9, end),
            [new(2027, 9, 5), new(2027, 9, 6), new(2027, 9, 6)]));

    /// <summary>Three weekday holidays surround a weekend, leaving only the outer two days.</summary>
    [Fact]
    public void ExcludesMultipleHolidaysAcrossMonths() =>
        Assert.Equal(2, LeaveCalculator.CountWorkingDays(new(2027, 10, 28), new(2027, 11, 3),
            [new(2027, 10, 29), new(2027, 11, 1), new(2027, 11, 2)]));

    /// <summary>Includes the extra weekday when February ends on a leap Tuesday.</summary>
    [Fact]
    public void CountsLeapTuesday() =>
        Assert.Equal(3, LeaveCalculator.CountWorkingDays(new(2028, 2, 28), new(2028, 3, 1), []));

    /// <summary>Checks single-day extremes without advancing outside the representable date range.</summary>
    [Fact]
    public void ExtremeDatesDoNotOverflow()
    {
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MinValue, DateOnly.MinValue, []));
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MaxValue, DateOnly.MaxValue, []));
    }

    /// <summary>Compares candidate ranges with a fixed Friday-to-Sunday period, including shared endpoints.</summary>
    /// <param name="start">The first day number in February 2027.</param>
    /// <param name="end">The last day number in February 2027.</param>
    /// <param name="expected">The independently specified result for these bounds.</param>
    [Theory]
    [InlineData(1, 4, false)]
    [InlineData(1, 5, true)]
    [InlineData(6, 6, true)]
    [InlineData(7, 8, true)]
    [InlineData(8, 9, false)]
    public void IntersectionIncludesSharedWeekendBoundaries(int start, int end, bool expected)
    {
        var intersects = LeaveCalculator.Intersects(new(2027, 2, 5), new(2027, 2, 7)).Compile();
        Assert.Equal(expected, intersects(new LeaveRequest
        {
            LeaveTypeCode = "Annual",
            StartDate = new(2027, 2, start),
            EndDate = new(2027, 2, end)
        }));
    }
}
