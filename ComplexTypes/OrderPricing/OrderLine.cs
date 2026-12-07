namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// One item on an <see cref="Order"/>.
/// </summary>
public sealed class OrderLine
{
    /// <summary>The product code. Lines without one are skipped.</summary>
    public string Sku { get; set; } = string.Empty;

    /// <summary>A description of the product, for people reading the result.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>How many units are ordered. Must be greater than zero.</summary>
    public decimal Quantity { get; set; }

    /// <summary>The price of one unit, excluding tax. Must not be negative.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>A line discount from 0 to 50 percent.</summary>
    public decimal DiscountPercent { get; set; }
}
