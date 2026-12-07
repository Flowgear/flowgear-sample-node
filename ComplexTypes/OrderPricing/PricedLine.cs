namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// One priced line in a <see cref="PricedOrder"/>. Its public properties become the fields of each item in <c>Lines</c>.
/// </summary>
public sealed class PricedLine
{
    /// <summary>The 1-based position of the line in the original order, counting skipped lines.</summary>
    public required int LineNumber { get; init; }

    /// <summary>The product code.</summary>
    public required string Sku { get; init; }

    /// <summary>The quantity ordered.</summary>
    public required decimal Quantity { get; init; }

    /// <summary>The unit price, excluding tax.</summary>
    public required decimal UnitPrice { get; init; }

    /// <summary>The line discount amount.</summary>
    public required decimal Discount { get; init; }

    /// <summary>Quantity times unit price, less the discount.</summary>
    public required decimal Total { get; init; }
}
