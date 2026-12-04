# Order Pricing

Takes a structured object, processes it, and returns a structured result with several values.

## Price Order

| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `Order` | Object | | The order to price. See below. |
| `CustomerTier` | `Standard`, `Silver` or `Gold` | `Standard` | The customer's loyalty tier, which sets the order-level discount. |
| `TaxRatePercent` | Decimal | `15` | The tax rate to apply, for example 15 for 15%. |

An `Order` looks like this:

```json
{
  "OrderNumber": "SO-1001",
  "Currency": "ZAR",
  "Customer": { "Id": "C-1", "Name": "Ada Lovelace" },
  "Lines": [
    { "Sku": "A-100", "Description": "Widget", "Quantity": 2, "UnitPrice": 100, "DiscountPercent": 10 },
    { "Sku": "B-200", "Description": "Gadget", "Quantity": 1, "UnitPrice": 50, "DiscountPercent": 0 }
  ]
}
```

The Method returns these values:

| Return | Description |
| --- | --- |
| `OrderNumber`, `Currency` | Copied from the order. |
| `Lines` | One item per priced line: `LineNumber`, `Sku`, `Quantity`, `UnitPrice`, `Discount`, `Total`. |
| `Subtotal` | The sum of the line totals. |
| `TierDiscount` | 5% of the subtotal for `Silver` customers, 10% for `Gold`. |
| `Tax` | `TaxRatePercent` of the subtotal after the tier discount. |
| `Total` | The discounted subtotal plus tax. |
| `Warnings` | Problems that did not stop the order being priced, as one comma-separated value. Empty when there are none. |
| `HasWarnings` | Whether there are any warnings, for branching in a Workflow. |

For the example above with `CustomerTier` set to `Gold` and the default tax rate, `Total` is 238.05. Amounts are rounded to 2 decimal places, with halves rounded away from zero.

### Warnings instead of errors

An empty line, a line without a SKU, with a quantity of zero or less, or with a negative price is skipped. A line discount below 0% or above 50% is corrected. A repeated SKU is priced but flagged. Each of these adds a message to `Warnings` instead of failing the Step, so one bad line does not stop a batch of orders. Missing `Lines` are priced as an order with nothing to price.

Problems with the order as a whole still fail the Step: a missing order, a tax rate outside 0 to 100, a `CustomerTier` that is not `Standard`, `Silver` or `Gold` (for example, a number mapped from another Step), or amounts too large to calculate.

`Warnings` is a list of messages returned as one CSV value, which is how Flowgear Nodes return lists of strings: `First, Second, Third`. A message that contains a comma or a double quote, or starts or ends with a space, is wrapped in double quotes, and double quotes inside it are doubled. See [`Csv.cs`](Csv.cs).

## What to look at

* [`Order.cs`](Order.cs), [`Customer.cs`](Customer.cs), [`OrderLine.cs`](OrderLine.cs): an input object is an ordinary class with public get/set properties. Nested objects and lists become nested fields in the designer. The customer tier is a separate enum Parameter rather than a property of `Customer`, because an enum nested in an object Parameter currently accepts only the choice's number, not its name.
* [`PricedOrder.cs`](PricedOrder.cs): `[FgReturnContainer]` with `[FgReturn]` on each member returns several values from one Method. Members can be lists of objects, such as `Lines`. A Method that returns a container does not need a return value name.
* [`OrderPricingNode.cs`](OrderPricingNode.cs): the processing. Apart from the attributes it is plain C#, so the tests call it directly.
* [`OrderPricingConstants.cs`](OrderPricingConstants.cs): the rates, limits and messages, shared with the tests.

## Try it

Publish the Node as described in the [repository README](../../README.md), add **Sample Order Pricing → Price Order** to a Workflow, map the example order above into `Order`, and choose `Gold` for `CustomerTier`.
