using System.ComponentModel;
using Flowgear.Sdk;

namespace Flowgear.Samples.BusinessDays;

/// <summary>
/// The simplest kind of Node: scalar values in, a single scalar value out, and no Connection.
/// </summary>
/// <remarks>
/// <para>
/// Flowgear creates the class through its public parameterless constructor, so keep it
/// stateless. Everything a Method needs arrives through its Parameters.
/// </para>
/// <para>
/// <see cref="SupportedClusters.Anywhere"/> lets Workflows on the cloud runtime and on local
/// runtimes use the Node. It is a pure calculation with no Connection, so it behaves the same on
/// both. Use <see cref="SupportedClusters.CloudRuntime"/> only for a Node that needs services
/// available only in the cloud.
/// </para>
/// </remarks>
[FgNode("v2.SampleBusinessDays", "Sample Business Days", SupportedClusters.Anywhere, "business-days.svg")]
public sealed class BusinessDaysNode
{
    /// <summary>
    /// Counts the working days in a period.
    /// </summary>
    /// <param name="startDate">The first day of the period. Only the date part is used.</param>
    /// <param name="endDate">The last day of the period. Only the date part is used.</param>
    /// <param name="includeEndDate">Whether the end date itself is counted.</param>
    /// <param name="weekend">Which days are not working days.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <returns>The number of working days, returned to the Workflow as <c>BusinessDays</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="endDate"/> is before <paramref name="startDate"/>, or <paramref name="weekend"/> is not a defined choice.</exception>
    /// <remarks>
    /// The <see cref="FgParameterAttribute"/> display names become the Step's Parameter names,
    /// so they use PascalCase without spaces. Optional Parameters declare their default twice:
    /// the C# default for callers, and <see cref="DefaultValueAttribute"/> for the designer.
    /// </remarks>
    [FgMethod.Invoke(NodeTypes.Processor, "Count Business Days", "Counts the working days between two dates.", "BusinessDays")]
    public Task<int> CountBusinessDaysAsync(
        [FgParameter(BusinessDaysConstants.START_DATE_PARAMETER, "The first day of the period.")] DateTime startDate,
        [FgParameter("EndDate", "The last day of the period. Must not be before StartDate.")] DateTime endDate,
        [FgParameter("IncludeEndDate", "Whether to count the end date itself.")]
        [DefaultValue(true)]
        bool includeEndDate = true,
        [FgParameter(BusinessDaysConstants.WEEKEND_PARAMETER, BusinessDaysConstants.WEEKEND_PARAMETER_DESCRIPTION)]
        [DefaultValue(WeekendDays.SaturdaySunday)]
        WeekendDays weekend = WeekendDays.SaturdaySunday,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSupported(weekend);

        var start = startDate.Date;
        var end = endDate.Date;
        if (end < start)
        {
            throw new ArgumentException(BusinessDaysConstants.END_BEFORE_START, nameof(endDate));
        }

        var dayCount = (end - start).Days + (includeEndDate ? 1 : 0);

        // Every full week has the same number of working days, so only the remainder needs checking.
        var fullWeeks = dayCount / BusinessDaysConstants.DAYS_PER_WEEK;
        var businessDays = fullWeeks * (BusinessDaysConstants.DAYS_PER_WEEK - CountWeekendDaysPerWeek(weekend));

        // Offsets, not dates, so the loop never steps past 31 December 9999.
        for (var offset = fullWeeks * BusinessDaysConstants.DAYS_PER_WEEK; offset < dayCount; offset++)
        {
            if (!IsWeekend(start.AddDays(offset), weekend))
            {
                businessDays++;
            }
        }

        return Task.FromResult(businessDays);
    }

    /// <summary>
    /// Moves a date forwards or backwards by a number of working days.
    /// </summary>
    /// <param name="startDate">The date to start from. Only the date part is used, and the date itself is not counted.</param>
    /// <param name="days">How many working days to move, at most <see cref="BusinessDaysConstants.MAX_DAYS"/> either way. Negative values move backwards.</param>
    /// <param name="weekend">Which days are not working days.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <returns>The resulting date, returned to the Workflow as <c>Date</c>.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="days"/> is out of range, <paramref name="weekend"/> is not a defined choice, or the
    /// result would fall outside the dates .NET supports.
    /// </exception>
    [FgMethod.Invoke(NodeTypes.Processor, "Add Business Days", "Adds or subtracts working days from a date.", "Date")]
    public Task<DateTime> AddBusinessDaysAsync(
        [FgParameter(BusinessDaysConstants.START_DATE_PARAMETER, "The date to start from. It is not counted.")] DateTime startDate,
        [FgParameter("Days", "How many working days to add. Use a negative number to go back.")] int days,
        [FgParameter(BusinessDaysConstants.WEEKEND_PARAMETER, BusinessDaysConstants.WEEKEND_PARAMETER_DESCRIPTION)]
        [DefaultValue(WeekendDays.SaturdaySunday)]
        WeekendDays weekend = WeekendDays.SaturdaySunday,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSupported(weekend);

        if (days is < -BusinessDaysConstants.MAX_DAYS or > BusinessDaysConstants.MAX_DAYS)
        {
            throw new ArgumentException(BusinessDaysConstants.FormatDaysOutOfRange(days), nameof(days));
        }

        var date = startDate.Date;
        var step = days < 0 ? -1 : 1;

        try
        {
            for (var remaining = Math.Abs(days); remaining > 0;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                date = date.AddDays(step);
                if (!IsWeekend(date, weekend))
                {
                    remaining--;
                }
            }
        }
        catch (ArgumentOutOfRangeException exception)
        {
            // AddDays throws this past 31 December 9999 or before 1 January 0001.
            throw new ArgumentException(BusinessDaysConstants.DATE_OUT_OF_RANGE, nameof(days), exception);
        }

        return Task.FromResult(date);
    }

    /// <summary>
    /// Rejects a Weekend value that is not one of the drop-down choices, such as a number mapped from another Step.
    /// </summary>
    private static void EnsureSupported(WeekendDays weekend)
    {
        if (!Enum.IsDefined(weekend))
        {
            throw new ArgumentException(BusinessDaysConstants.FormatUnsupportedWeekend(weekend), nameof(weekend));
        }
    }

    /// <summary>
    /// Whether a date falls on the chosen weekend.
    /// </summary>
    private static bool IsWeekend(DateTime date, WeekendDays weekend) => weekend switch
    {
        WeekendDays.SaturdaySunday => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
        WeekendDays.FridaySaturday => date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday,
        WeekendDays.SundayOnly => date.DayOfWeek is DayOfWeek.Sunday,
        _ => throw new ArgumentException(BusinessDaysConstants.FormatUnsupportedWeekend(weekend), nameof(weekend))
    };

    /// <summary>
    /// How many days of each week the chosen weekend takes up.
    /// </summary>
    private static int CountWeekendDaysPerWeek(WeekendDays weekend) => weekend switch
    {
        WeekendDays.SaturdaySunday or WeekendDays.FridaySaturday => 2,
        WeekendDays.SundayOnly => 1,
        _ => throw new ArgumentException(BusinessDaysConstants.FormatUnsupportedWeekend(weekend), nameof(weekend))
    };
}
