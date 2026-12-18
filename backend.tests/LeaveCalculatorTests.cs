using Leave.Api.Data;
using Leave.Api.Leave;

namespace Leave.Api.Tests;

public sealed class LeaveCalculatorTests
{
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

    [Fact]
    public void CountsLeapTuesday() =>
        Assert.Equal(3, LeaveCalculator.CountWorkingDays(new(2028, 2, 28), new(2028, 3, 1)));

    [Fact]
    public void ExtremeDatesDoNotOverflow()
    {
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MinValue, DateOnly.MinValue));
        Assert.Equal(1, LeaveCalculator.CountWorkingDays(DateOnly.MaxValue, DateOnly.MaxValue));
    }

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
