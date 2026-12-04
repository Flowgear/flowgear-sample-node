namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// The order passed to <see cref="OrderPricingNode.PriceOrderAsync"/>.
/// </summary>
/// <remarks>
/// An input object is an ordinary class. Its public properties, including nested objects and
/// lists, become the fields that a Workflow author maps in the designer. Flowgear creates it
/// with the parameterless constructor and sets the properties, so they need public setters.
/// </remarks>
public sealed class Order
{
    /// <summary>The order's reference, copied to the result.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>The ISO 4217 currency code, copied to the result. All amounts are in this currency.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>The customer placing the order.</summary>
    public Customer Customer { get; set; } = new();

    /// <summary>The items ordered.</summary>
    public List<OrderLine> Lines { get; set; } = [];
}
