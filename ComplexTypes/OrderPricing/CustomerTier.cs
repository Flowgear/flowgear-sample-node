namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// A customer's loyalty tier.
/// </summary>
public enum CustomerTier
{
    /// <summary>No order-level discount.</summary>
    Standard,

    /// <summary>5% off the order subtotal.</summary>
    Silver,

    /// <summary>10% off the order subtotal.</summary>
    Gold
}
