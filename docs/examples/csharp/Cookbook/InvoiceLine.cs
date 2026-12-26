using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public sealed class InvoiceLine
{
    private readonly IGenericExpression<decimal> amount;

    public InvoiceLine(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("quantity", typeof(int));
        context.Variables.DefineVariable("unitPrice", typeof(decimal));
        amount = context.CompileGeneric<decimal>(formula);
    }

    public decimal CalculateUnrounded(int quantity, decimal unitPrice)
    {
        amount.Context.Variables["quantity"] = quantity;
        amount.Context.Variables["unitPrice"] = unitPrice;
        return amount.Evaluate();
    }

    public decimal Calculate(int quantity, decimal unitPrice) =>
        Math.Round(CalculateUnrounded(quantity, unitPrice), 2, MidpointRounding.ToEven);
}
