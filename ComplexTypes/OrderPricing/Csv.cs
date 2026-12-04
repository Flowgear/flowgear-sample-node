using System.Text;

namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// Writes a list of strings as one CSV value, which is how Flowgear Nodes return string lists.
/// </summary>
/// <remarks>
/// Items are joined with a comma and a space, for example <c>First, Second, Third</c>. An item is
/// wrapped in double quotes when it is empty, contains a comma or a double quote, or starts or
/// ends with whitespace; double quotes inside it are doubled, as in RFC 4180. Items are never
/// trimmed. An empty list gives an empty string.
/// </remarks>
internal static class Csv
{
    /// <summary>
    /// Joins <paramref name="items"/> into one CSV value.
    /// </summary>
    public static string Join(IEnumerable<string> items) => string.Join(OrderPricingConstants.CSV_SEPARATOR, items.Select(Quote));

    /// <summary>
    /// Quotes one item when it would otherwise be misread.
    /// </summary>
    private static string Quote(string item)
    {
        var needsQuotes = item.Length == 0
            || item.Contains(',')
            || item.Contains('"')
            || char.IsWhiteSpace(item[0])
            || char.IsWhiteSpace(item[^1]);

        if (!needsQuotes)
        {
            return item;
        }

        return new StringBuilder(item.Length + 2)
            .Append('"')
            .Append(item.Replace("\"", "\"\"", StringComparison.Ordinal))
            .Append('"')
            .ToString();
    }
}
