namespace Flowgear.Samples.BusinessDays;

/// <summary>
/// The choices for the Weekend Parameter. An enum Parameter is shown as a drop-down list.
/// </summary>
public enum WeekendDays
{
    /// <summary>Saturday and Sunday are not working days.</summary>
    SaturdaySunday,

    /// <summary>Friday and Saturday are not working days.</summary>
    FridaySaturday,

    /// <summary>Only Sunday is not a working day.</summary>
    SundayOnly
}
