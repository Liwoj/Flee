using System;
using System.Globalization;
using Flee.PublicTypes;

var context = new ExpressionContext();
context.Options.ParseCulture = CultureInfo.InvariantCulture;
if (context.CompileGeneric<long>("cast(42, long)").Evaluate() != 42L)
{
    throw new InvalidOperationException("Incorrect cast without built-in imports.");
}

if (context.CompileGeneric<int>("40 + 2").Evaluate() != 42)
{
    throw new InvalidOperationException("Incorrect sum.");
}

if (context.CompileGeneric<int>("50 - 6 - 2").Evaluate() != 42)
{
    throw new InvalidOperationException("Incorrect subtraction order.");
}

if (context.CompileGeneric<int>("2 * 3 ^ 2").Evaluate() != 18)
{
    throw new InvalidOperationException("Incorrect multiplication or power.");
}

context.Variables["x"] = 42;
if (context.CompileGeneric<int>("-x").Evaluate() != -42)
{
    throw new InvalidOperationException("Incorrect variable negation.");
}

if (!context.CompileGeneric<bool>("false or (not false and (1 << 2 = 4)) xor false").Evaluate())
{
    throw new InvalidOperationException("Incorrect logical expression.");
}

// Keep decimal operators in expression text so the consumer cannot preserve them for Flee.
context.Variables["price"] = 12.50m;
context.Variables["quantity"] = 3;
var total = context.CompileGeneric<decimal>("price * quantity");
if (!total.Evaluate().Equals(37.50m))
{
    throw new InvalidOperationException("Incorrect initial total.");
}

context.Variables["quantity"] = 5;
if (!total.Evaluate().Equals(62.50m))
{
    throw new InvalidOperationException("Incorrect total after updating quantity.");
}

CheckDecimal("price * 2.5M", 31.25m);
CheckDecimal("price / quantity", 2.50m);
CheckDecimal("price % 3", 0.50m);
CheckDecimal("price + quantity", 17.50m);
CheckDecimal("price - quantity", 7.50m);
CheckDecimal("-price", -12.50m);
CheckDecimal("cast(1.5, decimal)", 1.5m);
if (context.CompileGeneric<int>("cast(price, int)").Evaluate() != 12)
{
    throw new InvalidOperationException("Incorrect decimal conversion.");
}

string[] comparisons = {
    "price = 12.50M", "price <> quantity", "price > quantity",
    "quantity < price", "price >= 12.50M", "price <= 12.50M"
};
foreach (var comparison in comparisons)
{
    if (!context.CompileGeneric<bool>(comparison).Evaluate())
    {
        throw new InvalidOperationException($"Incorrect result for {comparison}.");
    }
}

Console.WriteLine("Trimmed operator checks passed.");

void CheckDecimal(string expression, decimal expected)
{
    if (!context.CompileGeneric<decimal>(expression).Evaluate().Equals(expected))
    {
        throw new InvalidOperationException($"Incorrect result for {expression}.");
    }
}
