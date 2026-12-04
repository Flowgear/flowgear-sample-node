using Flowgear.Sdk;

namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// The result of <see cref="OrderPricingNode.PriceOrderAsync"/>.
/// </summary>
/// <remarks>
/// <see cref="FgReturnContainerAttribute"/> turns each <see cref="FgReturnAttribute"/> member into
/// its own return value on the Step, so a Workflow can map <c>Total</c> or branch on
/// <c>HasWarnings</c> directly. Members can be objects or lists; their public properties become
/// the nested fields.
/// </remarks>
[FgReturnContainer]
public sealed class PricedOrder
{
    /// <summary>Copied from the order.</summary>
    [FgReturn("OrderNumber", "The order's reference.")]
    public required string OrderNumber { get; init; }

    /// <summary>Copied from the order.</summary>
    [FgReturn("Currency", "The currency of every amount.")]
    public required string Currency { get; init; }

    /// <summary>The lines that could be priced, in their original order.</summary>
    [FgReturn("Lines", "The priced lines. Lines that could not be priced are left out and listed in Warnings.")]
    public required List<PricedLine> Lines { get; init; }

    /// <summary>The sum of the line totals.</summary>
    [FgReturn("Subtotal", "The sum of the line totals, after line discounts.")]
    public required decimal Subtotal { get; init; }

    /// <summary>The customer-tier discount taken off the subtotal.</summary>
    [FgReturn("TierDiscount", "The discount for the customer's loyalty tier.")]
    public required decimal TierDiscount { get; init; }

    /// <summary>Tax on the subtotal after the tier discount.</summary>
    [FgReturn("Tax", "Tax on the discounted subtotal.")]
    public required decimal Tax { get; init; }

    /// <summary>The amount to charge.</summary>
    [FgReturn("Total", "The discounted subtotal plus tax.")]
    public required decimal Total { get; init; }

    /// <summary>
    /// Problems that were corrected or skipped instead of failing the Step, as one CSV value.
    /// </summary>
    /// <remarks>
    /// Flowgear Nodes return string lists as CSV. See <see cref="Csv"/> for the quoting rules.
    /// </remarks>
    [FgReturn("Warnings", "Problems found in the order that did not stop it being priced, separated by commas. Empty when there are none.")]
    public required string Warnings { get; init; }

    /// <summary>Lets a Workflow branch without inspecting the text.</summary>
    [FgReturn("HasWarnings", "Whether there are any warnings.")]
    public required bool HasWarnings { get; init; }
}
