namespace BusinessDays.Tests;

/// <summary>
/// Literals shared by the Business Days tests.
/// </summary>
internal static class BusinessDaysTestConstants
{
    /// <summary>Monday 1 December 2025: tests count from here.</summary>
    internal static readonly DateTime MONDAY = new(2025, 12, 1);

    /// <summary>A value outside the <c>WeekendDays</c> choices, as a mapped number could supply.</summary>
    internal const int UNDEFINED_ENUM_VALUE = 99;
}
