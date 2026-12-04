using Flowgear.Samples.OrderPricing;

namespace OrderPricing.Tests;

/// <summary>
/// Calls the Node's Method as ordinary C# so behavior can be checked without a Runtime.
/// </summary>
[TestClass]
public sealed class OrderPricingNodeTests
{
    private readonly OrderPricingNode _node = new();

    [TestMethod]
    public async Task PriceOrderAsync_AppliesLineDiscountTierDiscountAndTax()
    {
        var order = CreateOrder(
            new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 2, UnitPrice = 100m, DiscountPercent = 10m },
            new OrderLine { Sku = OrderPricingTestConstants.SKU_B, Quantity = 1, UnitPrice = 50m });

        var priced = await _node.PriceOrderAsync(order, CustomerTier.Gold);

        // A: 200 - 20 = 180. B: 50. Subtotal 230. Gold 10% = 23. Taxable 207. Default 15% tax 31.05.
        Assert.AreEqual(OrderPricingTestConstants.ORDER_NUMBER, priced.OrderNumber);
        Assert.AreEqual(OrderPricingTestConstants.CURRENCY, priced.Currency);
        Assert.HasCount(2, priced.Lines);
        Assert.AreEqual(20m, priced.Lines[0].Discount);
        Assert.AreEqual(180m, priced.Lines[0].Total);
        Assert.AreEqual(230m, priced.Subtotal);
        Assert.AreEqual(23m, priced.TierDiscount);
        Assert.AreEqual(31.05m, priced.Tax);
        Assert.AreEqual(238.05m, priced.Total);
        Assert.AreEqual(string.Empty, priced.Warnings);
        Assert.IsFalse(priced.HasWarnings);
    }

    [TestMethod]
    [DataRow(CustomerTier.Standard, 0)]
    [DataRow(CustomerTier.Silver, 5)]
    [DataRow(CustomerTier.Gold, 10)]
    public async Task PriceOrderAsync_AppliesTheTierDiscount(CustomerTier tier, int expectedDiscount)
    {
        var order = CreateOrder(new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 1, UnitPrice = 100m });

        var priced = await _node.PriceOrderAsync(order, tier, taxRatePercent: 0m);

        Assert.AreEqual(expectedDiscount, priced.TierDiscount);
        Assert.AreEqual(100m - expectedDiscount, priced.Total);
    }

    [TestMethod]
    public async Task PriceOrderAsync_DefaultsToTheStandardTier()
    {
        var order = CreateOrder(new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 1, UnitPrice = 100m });

        var priced = await _node.PriceOrderAsync(order, taxRatePercent: 0m);

        Assert.AreEqual(0m, priced.TierDiscount);
    }

    [TestMethod]
    public async Task PriceOrderAsync_RoundsHalfAwayFromZero()
    {
        var order = CreateOrder(new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 1, UnitPrice = 0.10m });

        var priced = await _node.PriceOrderAsync(order, taxRatePercent: 25m);

        // 0.025 rounds to 0.03, where banker's rounding would give 0.02.
        Assert.AreEqual(0.03m, priced.Tax);
    }

    [TestMethod]
    public async Task PriceOrderAsync_SkipsInvalidLinesWithWarnings()
    {
        var order = CreateOrder(
            new OrderLine { Sku = "", Quantity = 1, UnitPrice = 10m },
            new OrderLine { Sku = OrderPricingTestConstants.SKU_B, Quantity = 0, UnitPrice = 10m },
            new OrderLine { Sku = "C", Quantity = 1, UnitPrice = -1m },
            null!,
            new OrderLine { Sku = "D", Quantity = 1, UnitPrice = 10m });

        var priced = await _node.PriceOrderAsync(order, taxRatePercent: 0m);

        Assert.HasCount(1, priced.Lines);
        Assert.AreEqual(5, priced.Lines[0].LineNumber);
        Assert.AreEqual(10m, priced.Total);
        Assert.AreEqual(Csv.Join(
        [
            OrderPricingConstants.FormatLineSkipped(1, OrderPricingConstants.NO_SKU),
            OrderPricingConstants.FormatLineSkipped(2, OrderPricingConstants.FormatQuantityNotPositive(0)),
            OrderPricingConstants.FormatLineSkipped(3, OrderPricingConstants.FormatNegativeUnitPrice(-1m)),
            OrderPricingConstants.FormatLineSkipped(4, OrderPricingConstants.EMPTY_LINE)
        ]), priced.Warnings);
    }

    [TestMethod]
    public async Task PriceOrderAsync_CorrectsDiscountsAndFlagsRepeatedSkus()
    {
        const decimal tooLarge = 80m;
        var order = CreateOrder(
            new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 1, UnitPrice = 100m, DiscountPercent = tooLarge },
            new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = 1, UnitPrice = 100m, DiscountPercent = -5m });

        var priced = await _node.PriceOrderAsync(order, taxRatePercent: 0m);

        Assert.AreEqual(100m - OrderPricingConstants.MAX_LINE_DISCOUNT_PERCENT, priced.Lines[0].Total);
        Assert.AreEqual(100m, priced.Lines[1].Total);
        Assert.AreEqual(Csv.Join(
        [
            OrderPricingConstants.FormatDiscountReduced(1, tooLarge),
            OrderPricingConstants.FormatRepeatedSku(2, OrderPricingTestConstants.SKU_A),
            OrderPricingConstants.FormatNegativeDiscount(2)
        ]), priced.Warnings);
        Assert.IsTrue(priced.HasWarnings);
    }

    [TestMethod]
    public async Task PriceOrderAsync_PricesAMissingCustomerAndMissingLinesWithAWarning()
    {
        var order = new Order { OrderNumber = OrderPricingTestConstants.ORDER_NUMBER, Customer = null!, Lines = null! };

        var priced = await _node.PriceOrderAsync(order);

        Assert.AreEqual(0m, priced.Total);
        Assert.AreEqual(OrderPricingConstants.NO_PRICEABLE_LINES, priced.Warnings);
    }

    [TestMethod]
    public async Task PriceOrderAsync_RejectsAMissingOrder()
    {
        var exception = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => _node.PriceOrderAsync(null!));

        Assert.StartsWith(OrderPricingConstants.NO_ORDER, exception.Message);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(101)]
    public async Task PriceOrderAsync_RejectsAnInvalidTaxRate(int taxRatePercent)
    {
        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _node.PriceOrderAsync(CreateOrder(), taxRatePercent: taxRatePercent));

        Assert.StartsWith(OrderPricingConstants.FormatTaxRateOutOfRange(taxRatePercent), exception.Message);
    }

    [TestMethod]
    public async Task PriceOrderAsync_RejectsAnUndefinedTier()
    {
        const CustomerTier undefined = (CustomerTier)OrderPricingTestConstants.UNDEFINED_ENUM_VALUE;

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.PriceOrderAsync(CreateOrder(), undefined));

        Assert.StartsWith(OrderPricingConstants.FormatUnsupportedTier(undefined), exception.Message);
    }

    [TestMethod]
    public async Task PriceOrderAsync_RejectsAmountsTooLargeToCalculate()
    {
        var order = CreateOrder(
            new OrderLine { Sku = OrderPricingTestConstants.SKU_A, Quantity = decimal.MaxValue, UnitPrice = 2m });

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => _node.PriceOrderAsync(order));

        Assert.StartsWith(OrderPricingConstants.AMOUNTS_TOO_LARGE, exception.Message);
    }

    [TestMethod]
    public async Task PriceOrderAsync_StopsWhenCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => _node.PriceOrderAsync(CreateOrder(), cancellationToken: cancellation.Token));
    }

    [TestMethod]
    [DataRow(new[] { "First", "Second", "Third" }, "First, Second, Third")]
    [DataRow(new[] { "SKU 'A,1'", "say \"hi\"" }, "\"SKU 'A,1'\", \"say \"\"hi\"\"\"")]
    [DataRow(new[] { " padded ", "" }, "\" padded \", \"\"")]
    [DataRow(new string[0], "")]
    public void Csv_QuotesItemsThatWouldOtherwiseBeMisread(string[] items, string expected)
    {
        Assert.AreEqual(expected, Csv.Join(items));
    }

    [TestMethod]
    public void DefaultTaxRate_TextMatchesTheValue()
    {
        Assert.AreEqual(OrderPricingConstants.DEFAULT_TAX_RATE_PERCENT, decimal.Parse(OrderPricingConstants.DEFAULT_TAX_RATE_PERCENT_TEXT, System.Globalization.CultureInfo.InvariantCulture));
    }

    private static Order CreateOrder(params OrderLine[] lines) => new()
    {
        OrderNumber = OrderPricingTestConstants.ORDER_NUMBER,
        Currency = OrderPricingTestConstants.CURRENCY,
        Customer = new Customer { Id = "C-1", Name = "Ada Lovelace" },
        Lines = [.. lines]
    };
}
