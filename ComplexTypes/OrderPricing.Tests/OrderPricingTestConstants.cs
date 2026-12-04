namespace OrderPricing.Tests;

/// <summary>
/// Literals shared by the Order Pricing tests.
/// </summary>
internal static class OrderPricingTestConstants
{
    internal const string ORDER_NUMBER = "SO-1001";
    internal const string CURRENCY = "ZAR";
    internal const string SKU_A = "A";
    internal const string SKU_B = "B";

    /// <summary>A value outside the <c>CustomerTier</c> choices, as a mapped number could supply.</summary>
    internal const int UNDEFINED_ENUM_VALUE = 99;
}
