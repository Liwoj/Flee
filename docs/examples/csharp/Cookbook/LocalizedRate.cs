using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public enum FormulaFormat { DecimalPoint, DecimalComma }

public sealed record StoredFormula(string Text, FormulaFormat Format);

public sealed class LocalizedRate
{
    private readonly IGenericExpression<decimal> rate;

    public LocalizedRate(StoredFormula formula)
    {
        var context = CreateContext(formula.Format);
        context.Variables.DefineVariable("units", typeof(int));
        rate = context.CompileGeneric<decimal>(formula.Text);
    }

    public decimal Calculate(int units)
    {
        rate.Context.Variables["units"] = units;
        return rate.Evaluate();
    }

    public static ExpressionContext CreateContext(FormulaFormat format)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        switch (format)
        {
            case FormulaFormat.DecimalPoint:
                break;
            case FormulaFormat.DecimalComma:
                context.ParserOptions.DecimalSeparator = ',';
                context.ParserOptions.FunctionArgumentSeparator = ';';
                context.ParserOptions.RecreateParser();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format));
        }
        return context;
    }
}
