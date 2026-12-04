# Business Days

The simplest kind of Node: scalar values in, one scalar value out, no Connection.

## Methods

### Count Business Days

Counts the working days from `StartDate` to `EndDate`.

| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `StartDate` | Date | | The first day of the period. |
| `EndDate` | Date | | The last day of the period. Must not be before `StartDate`. |
| `IncludeEndDate` | True/false | `true` | Whether to count the end date itself. |
| `Weekend` | Drop-down list | `SaturdaySunday` | `SaturdaySunday`, `FridaySaturday` or `SundayOnly`. |

Returns `BusinessDays`, a whole number. Only the date part of each date is used.

### Add Business Days

Moves `StartDate` forwards or backwards by `Days` working days. The start date itself is not counted, so adding 1 to a Friday gives the next Monday.

| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `StartDate` | Date | | The date to start from. |
| `Days` | Whole number | | How many working days to add, from -100,000 to 100,000. Use a negative number to go back. |
| `Weekend` | Drop-down list | `SaturdaySunday` | As above. |

Returns `Date`.

### Errors

Both Methods fail the Step with a message that says what to change when `EndDate` is before `StartDate`, `Days` is out of range, the result would fall after 31 December 9999 or before 1 January 0001, or `Weekend` is not one of its choices (for example, a number mapped from another Step).

## What to look at

* [`BusinessDaysNode.cs`](BusinessDaysNode.cs): the whole Node. `[FgNode]` marks the class, `[FgMethod.Invoke]` marks each Method, and `[FgParameter]` names each Parameter.
* The `[FgParameter]` display names, such as `StartDate`, become the Step's Parameter names in Workflows, so they use PascalCase without spaces.
* Optional Parameters have both a C# default value and `[DefaultValue]`. The designer reads the attribute.
* [`WeekendDays.cs`](WeekendDays.cs): an enum Parameter, shown as a drop-down list.
* [`BusinessDaysConstants.cs`](BusinessDaysConstants.cs): shared Parameter names, limits and error messages. The tests use the same constants.
* Each Method accepts a `CancellationToken`. Flowgear supplies it, so it does not appear in the designer.

## Try it

Publish the Node as described in the [repository README](../../README.md), then add **Sample Business Days → Count Business Days** to a Workflow. Set `StartDate` to a Monday and `EndDate` to the Sunday after it. `BusinessDays` is 5.
