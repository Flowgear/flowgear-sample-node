namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// Every rate, limit and message the Node uses, in one place.
/// </summary>
/// <remarks>
/// Tests use the same constants and formatters rather than copying literals.
/// </remarks>
internal static class OrderPricingConstants
{
    /// <summary>The tax rate used when the Step leaves TaxRatePercent empty.</summary>
    internal const decimal DEFAULT_TAX_RATE_PERCENT = 15m;

    /// <summary>
    /// <see cref="DEFAULT_TAX_RATE_PERCENT"/> as text, for <c>[DefaultValue(typeof(decimal), ...)]</c>,
    /// because attributes cannot take a decimal constant.
    /// </summary>
    internal const string DEFAULT_TAX_RATE_PERCENT_TEXT = "15";

    /// <summary>The highest tax rate accepted.</summary>
    internal const decimal MAX_TAX_RATE_PERCENT = 100m;

    /// <summary>The largest line discount accepted. Higher values are reduced to this and reported as a warning.</summary>
    internal const decimal MAX_LINE_DISCOUNT_PERCENT = 50m;

    /// <summary>The order discount for <see cref="CustomerTier.Silver"/> customers.</summary>
    internal const decimal SILVER_DISCOUNT_PERCENT = 5m;

    /// <summary>The order discount for <see cref="CustomerTier.Gold"/> customers.</summary>
    internal const decimal GOLD_DISCOUNT_PERCENT = 10m;

    /// <summary>Divides a percentage into a fraction.</summary>
    internal const decimal PERCENT = 100m;

    /// <summary>Amounts are rounded to cents.</summary>
    internal const int MONEY_DECIMALS = 2;

    /// <summary>Separates the items of a CSV value, as in <c>First, Second, Third</c>.</summary>
    internal const string CSV_SEPARATOR = ", ";

    internal const string NO_ORDER = "Order was not provided.";
    internal const string NO_PRICEABLE_LINES = "The order has no lines that could be priced.";
    internal const string AMOUNTS_TOO_LARGE = "The order's amounts are too large to calculate. Check each line's Quantity and UnitPrice.";

    internal static string FormatTaxRateOutOfRange(decimal taxRatePercent) =>
        $"TaxRatePercent must be from 0 to {MAX_TAX_RATE_PERCENT}, but was {taxRatePercent}.";

    internal static string FormatUnsupportedTier(CustomerTier tier) =>
        $"CustomerTier '{tier}' is not supported. Choose {string.Join(", ", Enum.GetNames<CustomerTier>())}.";

    internal static string FormatLineSkipped(int lineNumber, string problem) => $"Line {lineNumber} was skipped: {problem}";

    internal const string EMPTY_LINE = "the line is empty.";
    internal const string NO_SKU = "it has no SKU.";

    internal static string FormatQuantityNotPositive(decimal quantity) => $"its quantity ({quantity}) must be greater than zero.";

    internal static string FormatNegativeUnitPrice(decimal unitPrice) => $"its unit price ({unitPrice}) must not be negative.";

    internal static string FormatRepeatedSku(int lineNumber, string sku) =>
        $"Line {lineNumber} repeats SKU '{sku}'. It was priced separately.";

    internal static string FormatNegativeDiscount(int lineNumber) =>
        $"Line {lineNumber} had a negative discount. No discount was applied.";

    internal static string FormatDiscountReduced(int lineNumber, decimal discountPercent) =>
        $"Line {lineNumber} had a {discountPercent}% discount. It was reduced to {MAX_LINE_DISCOUNT_PERCENT}%.";
}
