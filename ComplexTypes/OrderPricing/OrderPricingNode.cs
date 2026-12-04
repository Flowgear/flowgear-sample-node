using System.ComponentModel;
using Flowgear.Sdk;

namespace Flowgear.Samples.OrderPricing;

/// <summary>
/// Takes a structured object, processes it, and returns a structured result with several values.
/// </summary>
/// <remarks>
/// <see cref="SupportedClusters.Anywhere"/> lets Workflows on the cloud runtime and on local
/// runtimes use the Node. Pricing is a pure calculation with no Connection, so it behaves the same
/// on both.
/// </remarks>
[FgNode("v2.SampleOrderPricing", "Sample Order Pricing", SupportedClusters.Anywhere, "order-pricing.svg")]
public sealed class OrderPricingNode
{
    /// <summary>
    /// Prices an order: line discounts, a customer-tier discount, then tax.
    /// </summary>
    /// <param name="order">The order to price.</param>
    /// <param name="customerTier">The customer's loyalty tier, which sets the order-level discount.</param>
    /// <param name="taxRatePercent">The tax rate to apply, for example 15 for 15%.</param>
    /// <param name="cancellationToken">Signalled when the Workflow is stopped.</param>
    /// <returns>The priced order. Its members become separate return values on the Step.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="order"/> is missing.</exception>
    /// <exception cref="ArgumentException">
    /// The tax rate is outside 0 to <see cref="OrderPricingConstants.MAX_TAX_RATE_PERCENT"/>, the
    /// customer tier is not a defined choice, or the amounts are too large to calculate.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Problems with individual lines are returned as warnings instead of failing the Step, so one
    /// bad line does not stop a batch of orders. Problems with the order as a whole still throw,
    /// because there is nothing sensible to return. Missing lines are priced as an order with no lines.
    /// </para>
    /// <para>
    /// The tier is a Parameter of its own rather than a property of <see cref="Customer"/>. Flowgear
    /// sets an enum Parameter from the choice's name, but an enum nested inside an object Parameter
    /// currently accepts only the choice's number.
    /// </para>
    /// </remarks>
    [FgMethod.Invoke(NodeTypes.Processor, "Price Order", "Calculates line totals, discounts, tax and the order total.")]
    public Task<PricedOrder> PriceOrderAsync(
        [FgParameter("Order", "The order to price.")] Order order,
        [FgParameter("CustomerTier", "The customer's loyalty tier, which sets the order-level discount.")]
        [DefaultValue(CustomerTier.Standard)]
        CustomerTier customerTier = CustomerTier.Standard,
        [FgParameter("TaxRatePercent", "The tax rate to apply, for example 15 for 15%.")]
        [DefaultValue(typeof(decimal), OrderPricingConstants.DEFAULT_TAX_RATE_PERCENT_TEXT)]
        decimal taxRatePercent = OrderPricingConstants.DEFAULT_TAX_RATE_PERCENT,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (order is null)
        {
            throw new ArgumentNullException(nameof(order), OrderPricingConstants.NO_ORDER);
        }

        if (taxRatePercent is < 0m or > OrderPricingConstants.MAX_TAX_RATE_PERCENT)
        {
            throw new ArgumentException(OrderPricingConstants.FormatTaxRateOutOfRange(taxRatePercent), nameof(taxRatePercent));
        }

        if (!Enum.IsDefined(customerTier))
        {
            // For example a number mapped from another Step that is not one of the choices.
            throw new ArgumentException(OrderPricingConstants.FormatUnsupportedTier(customerTier), nameof(customerTier));
        }

        var tierDiscountPercent = GetTierDiscountPercent(customerTier);

        try
        {
            return Task.FromResult(Price(order, tierDiscountPercent, taxRatePercent));
        }
        catch (OverflowException exception)
        {
            // Decimal arithmetic throws rather than wrapping; report it as a problem with the input.
            throw new ArgumentException(OrderPricingConstants.AMOUNTS_TOO_LARGE, nameof(order), exception);
        }
    }

    /// <summary>
    /// Does the arithmetic once the order as a whole has been validated.
    /// </summary>
    private static PricedOrder Price(Order order, decimal tierDiscountPercent, decimal taxRatePercent)
    {
        var warnings = new List<string>();
        var lines = PriceLines(order.Lines ?? [], warnings);

        if (lines.Count == 0)
        {
            warnings.Add(OrderPricingConstants.NO_PRICEABLE_LINES);
        }

        var subtotal = lines.Sum(line => line.Total);
        var tierDiscount = RoundMoney(subtotal * tierDiscountPercent / OrderPricingConstants.PERCENT);
        var taxable = subtotal - tierDiscount;
        var tax = RoundMoney(taxable * taxRatePercent / OrderPricingConstants.PERCENT);

        return new PricedOrder
        {
            OrderNumber = order.OrderNumber,
            Currency = order.Currency,
            Lines = lines,
            Subtotal = subtotal,
            TierDiscount = tierDiscount,
            Tax = tax,
            Total = taxable + tax,
            Warnings = Csv.Join(warnings),
            HasWarnings = warnings.Count > 0
        };
    }

    /// <summary>
    /// Prices each usable line, adding a warning for each line skipped or corrected.
    /// </summary>
    private static List<PricedLine> PriceLines(List<OrderLine> orderLines, List<string> warnings)
    {
        var priced = new List<PricedLine>();
        var seenSkus = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < orderLines.Count; index++)
        {
            var lineNumber = index + 1;
            var line = orderLines[index];

            if (FindProblem(line) is { } problem)
            {
                warnings.Add(OrderPricingConstants.FormatLineSkipped(lineNumber, problem));
                continue;
            }

            if (!seenSkus.Add(line.Sku))
            {
                warnings.Add(OrderPricingConstants.FormatRepeatedSku(lineNumber, line.Sku));
            }

            var discountPercent = ClampDiscount(line.DiscountPercent, lineNumber, warnings);
            var gross = line.Quantity * line.UnitPrice;
            var discount = RoundMoney(gross * discountPercent / OrderPricingConstants.PERCENT);

            priced.Add(new PricedLine
            {
                LineNumber = lineNumber,
                Sku = line.Sku,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                Discount = discount,
                Total = RoundMoney(gross) - discount
            });
        }

        return priced;
    }

    /// <summary>
    /// Says why a line cannot be priced, or returns <see langword="null"/> when it can.
    /// </summary>
    private static string? FindProblem(OrderLine? line)
    {
        if (line is null)
        {
            return OrderPricingConstants.EMPTY_LINE;
        }

        if (string.IsNullOrWhiteSpace(line.Sku))
        {
            return OrderPricingConstants.NO_SKU;
        }

        if (line.Quantity <= 0m)
        {
            return OrderPricingConstants.FormatQuantityNotPositive(line.Quantity);
        }

        if (line.UnitPrice < 0m)
        {
            return OrderPricingConstants.FormatNegativeUnitPrice(line.UnitPrice);
        }

        return null;
    }

    /// <summary>
    /// Keeps a line discount between 0 and <see cref="OrderPricingConstants.MAX_LINE_DISCOUNT_PERCENT"/>, with a warning when it changes.
    /// </summary>
    private static decimal ClampDiscount(decimal discountPercent, int lineNumber, List<string> warnings)
    {
        if (discountPercent < 0m)
        {
            warnings.Add(OrderPricingConstants.FormatNegativeDiscount(lineNumber));
            return 0m;
        }

        if (discountPercent > OrderPricingConstants.MAX_LINE_DISCOUNT_PERCENT)
        {
            warnings.Add(OrderPricingConstants.FormatDiscountReduced(lineNumber, discountPercent));
            return OrderPricingConstants.MAX_LINE_DISCOUNT_PERCENT;
        }

        return discountPercent;
    }

    /// <summary>
    /// The order discount for a loyalty tier. The caller has already rejected undefined tiers.
    /// </summary>
    private static decimal GetTierDiscountPercent(CustomerTier tier) => tier switch
    {
        CustomerTier.Standard => 0m,
        CustomerTier.Silver => OrderPricingConstants.SILVER_DISCOUNT_PERCENT,
        CustomerTier.Gold => OrderPricingConstants.GOLD_DISCOUNT_PERCENT,
        _ => throw new System.Diagnostics.UnreachableException()
    };

    /// <summary>
    /// Rounds to cents, halves away from zero, which matches how most invoices round, unlike .NET's default banker's rounding.
    /// </summary>
    private static decimal RoundMoney(decimal amount) =>
        Math.Round(amount, OrderPricingConstants.MONEY_DECIMALS, MidpointRounding.AwayFromZero);
}
