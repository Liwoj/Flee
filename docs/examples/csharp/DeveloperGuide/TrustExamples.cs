using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

#region Shipping
public sealed class ShippingQuote
{
    private readonly IGenericExpression<decimal> quote;

    public ShippingQuote()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("weight", typeof(decimal));
        quote = context.CompileGeneric<decimal>("3.00m + weight * 1.25m");
    }

    public decimal Calculate(decimal weight)
    {
        if (weight <= 0m || weight > 30m)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        quote.Context.Variables["weight"] = weight;
        decimal amount = quote.Evaluate();
        if (amount < 0m || amount > 40m)
        {
            throw new InvalidOperationException("Quote outside the permitted range.");
        }

        return amount;
    }
}
#endregion

#region Input
public sealed record PricingInput(
    decimal Amount,
    int Quantity,
    bool IsPreferredCustomer);
#endregion

public static class TrustExamples
{
    #region Price
    public static decimal Price(PricingInput input)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("order", typeof(PricingInput));
        var price = context.CompileGeneric<decimal>(
            "if(order.IsPreferredCustomer, order.Amount * 0.9m, order.Amount)");

        context.Variables["order"] = input;
        return price.Evaluate();
    }
    #endregion

    public static ExpressionContext SelectDiscount()
    {
        #region Select
        var context = new ExpressionContext();
        context.Imports.AddMethod(
            nameof(RetailPricing.Discount), typeof(RetailPricing), "pricing");
        #endregion
        return context;
    }

    public static IGenericExpression<decimal> Inspect(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddMethod(nameof(Carrier.Quote), typeof(Carrier), "shipping");
        context.Variables["weight"] = 2m;
        return context.CompileGeneric<decimal>(formula);
    }

    public static class Carrier
    {
        public static decimal Quote(decimal weight) => 3.00m + weight * 1.25m;
    }
}
