namespace Flowgear.Samples.BusinessDays;

/// <summary>
/// Every name, limit and message the Node uses, in one place.
/// </summary>
/// <remarks>
/// Parameter names are part of the Workflow contract, because Step mappings use them as keys.
/// Tests use the same constants and formatters rather than copying literals.
/// </remarks>
internal static class BusinessDaysConstants
{
    /// <summary>The start date Parameter on both Methods.</summary>
    internal const string START_DATE_PARAMETER = "StartDate";

    /// <summary>The weekend choice on both Methods.</summary>
    internal const string WEEKEND_PARAMETER = "Weekend";

    /// <summary>The designer description of <see cref="WEEKEND_PARAMETER"/>.</summary>
    internal const string WEEKEND_PARAMETER_DESCRIPTION = "Which days are not working days.";

    /// <summary>The number of days in a week.</summary>
    internal const int DAYS_PER_WEEK = 7;

    /// <summary>
    /// The most working days Add Business Days moves in either direction: roughly 380 years.
    /// </summary>
    /// <remarks>
    /// The Method steps one day at a time, so the bound also limits how long one call can take.
    /// </remarks>
    internal const int MAX_DAYS = 100_000;

    internal const string END_BEFORE_START = "EndDate must be on or after StartDate.";

    internal const string DATE_OUT_OF_RANGE =
        "The result is outside the supported dates, 1 January 0001 to 31 December 9999. Use a smaller Days value or a different StartDate.";

    internal static string FormatDaysOutOfRange(int days) =>
        $"Days must be from -{MAX_DAYS} to {MAX_DAYS}, but was {days}.";

    internal static string FormatUnsupportedWeekend(WeekendDays weekend) =>
        $"Weekend '{weekend}' is not supported. Choose {string.Join(", ", Enum.GetNames<WeekendDays>())}.";
}
