namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// The customer on an <see cref="Order"/>.
/// </summary>
public sealed class Customer
{
    /// <summary>The customer's identifier in the source system.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The customer's name.</summary>
    public string Name { get; set; } = string.Empty;
}
