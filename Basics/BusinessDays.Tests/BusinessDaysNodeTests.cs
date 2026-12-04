using Flowgear.Samples.BusinessDays;

namespace BusinessDays.Tests;

/// <summary>
/// Calls the Node's Methods as ordinary C# so behavior can be checked without a Runtime.
/// </summary>
[TestClass]
public sealed class BusinessDaysNodeTests
{
    private static readonly DateTime _monday = BusinessDaysTestConstants.MONDAY;

    private readonly BusinessDaysNode _node = new();

    [TestMethod]
    [DataRow(0, true, 1)]   // Monday to Monday
    [DataRow(0, false, 0)]
    [DataRow(4, true, 5)]   // Monday to Friday
    [DataRow(6, false, 5)]  // Monday to Sunday, not counting Sunday
    [DataRow(7, true, 6)]   // Monday to the next Monday
    [DataRow(27, true, 20)] // Four full weeks
    public async Task CountBusinessDaysAsync_CountsWeekdays(int daysAfterMonday, bool includeEndDate, int expected)
    {
        var count = await _node.CountBusinessDaysAsync(_monday, _monday.AddDays(daysAfterMonday), includeEndDate);

        Assert.AreEqual(expected, count);
    }

    [TestMethod]
    [DataRow(WeekendDays.SaturdaySunday, 5)]
    [DataRow(WeekendDays.FridaySaturday, 5)]
    [DataRow(WeekendDays.SundayOnly, 6)]
    public async Task CountBusinessDaysAsync_UsesTheChosenWeekend(WeekendDays weekend, int expected)
    {
        var count = await _node.CountBusinessDaysAsync(_monday, _monday.AddDays(6), weekend: weekend);

        Assert.AreEqual(expected, count);
    }

    [TestMethod]
    public async Task CountBusinessDaysAsync_IgnoresTheTimeOfDay()
    {
        var count = await _node.CountBusinessDaysAsync(_monday.AddHours(23), _monday.AddDays(1).AddHours(1));

        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public async Task CountBusinessDaysAsync_CountsUpToTheLastSupportedDate()
    {
        // 31 December 9999 is a Friday: the week ending there has five working days.
        var count = await _node.CountBusinessDaysAsync(DateTime.MaxValue.AddDays(-4), DateTime.MaxValue);

        Assert.AreEqual(5, count);
    }

    [TestMethod]
    public async Task CountBusinessDaysAsync_RejectsAnEndBeforeTheStart()
    {
        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.CountBusinessDaysAsync(_monday, _monday.AddDays(-1)));

        Assert.StartsWith(BusinessDaysConstants.END_BEFORE_START, exception.Message);
    }

    [TestMethod]
    [DataRow(4, WeekendDays.SaturdaySunday, 4)]   // Monday + 4 = Friday
    [DataRow(5, WeekendDays.SaturdaySunday, 7)]   // Monday + 5 = next Monday
    [DataRow(-1, WeekendDays.SaturdaySunday, -3)] // Monday - 1 = previous Friday
    [DataRow(0, WeekendDays.SaturdaySunday, 0)]
    [DataRow(4, WeekendDays.FridaySaturday, 6)]   // Monday + 4 = Sunday
    [DataRow(5, WeekendDays.SundayOnly, 5)]       // Monday + 5 = Saturday
    [DataRow(6, WeekendDays.SundayOnly, 7)]       // Monday + 6 = next Monday
    public async Task AddBusinessDaysAsync_SkipsWeekends(int days, WeekendDays weekend, int expectedDaysAfterMonday)
    {
        var date = await _node.AddBusinessDaysAsync(_monday, days, weekend);

        Assert.AreEqual(_monday.AddDays(expectedDaysAfterMonday), date);
    }

    [TestMethod]
    [DataRow(BusinessDaysConstants.MAX_DAYS + 1)]
    [DataRow(-BusinessDaysConstants.MAX_DAYS - 1)]
    public async Task AddBusinessDaysAsync_RejectsTooManyDays(int days)
    {
        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.AddBusinessDaysAsync(_monday, days));

        Assert.StartsWith(BusinessDaysConstants.FormatDaysOutOfRange(days), exception.Message);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public async Task AddBusinessDaysAsync_RejectsAResultOutsideTheSupportedDates(int days)
    {
        var start = days > 0 ? DateTime.MaxValue : DateTime.MinValue;

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.AddBusinessDaysAsync(start, days));

        Assert.StartsWith(BusinessDaysConstants.DATE_OUT_OF_RANGE, exception.Message);
    }

    [TestMethod]
    public async Task BothMethods_RejectAnUndefinedWeekend()
    {
        const WeekendDays undefined = (WeekendDays)BusinessDaysTestConstants.UNDEFINED_ENUM_VALUE;
        var expected = BusinessDaysConstants.FormatUnsupportedWeekend(undefined);

        var count = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.CountBusinessDaysAsync(_monday, _monday, weekend: undefined));
        var add = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.AddBusinessDaysAsync(_monday, 0, undefined));

        Assert.StartsWith(expected, count.Message);
        Assert.StartsWith(expected, add.Message);
    }

    [TestMethod]
    public async Task BothMethods_StopWhenCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => _node.CountBusinessDaysAsync(_monday, _monday, cancellationToken: cancellation.Token));
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => _node.AddBusinessDaysAsync(_monday, 1, cancellationToken: cancellation.Token));
    }
}
