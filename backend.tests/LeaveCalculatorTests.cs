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
        Assert.Equal(expected, LeaveCalculator.CountWorkingDays(new(2027, 2, start), new(2027, 2, end)));

    /// <summary>Includes the extra weekday when February ends on a leap Tuesday.</summary>
    [Fact]
    public void CountsLeapTuesday() =>
        Assert.Equal(3, LeaveCalculator.CountWorkingDays(new(2028, 2, 28), new(2028, 3, 1)));

    /// <summary>Checks single-day extremes without advancing outside the representable date range.</summary>
    [Fact]
    public void ExtremeDatesDoNotOverflow()
    {
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MinValue, DateOnly.MinValue));
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MaxValue, DateOnly.MaxValue));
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
