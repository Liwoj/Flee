using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public sealed record RuleExample(int Stock, int Requested, bool Expected);

public static class RuleValidation
{
    public static IGenericExpression<bool> Compile(string formula)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("stock", typeof(int));
        context.Variables.DefineVariable("requested", typeof(int));
        return context.CompileGeneric<bool>(formula);
    }

    public static bool Evaluate(IGenericExpression<bool> rule, int stock, int requested)
    {
        rule.Context.Variables["stock"] = stock;
        rule.Context.Variables["requested"] = requested;
        return rule.Evaluate();
    }

    public static void Validate(IGenericExpression<bool> candidate,
        IReadOnlyList<RuleExample> examples)
    {
        if (examples.Count == 0)
        {
            throw new ArgumentException("Supply at least one order.", nameof(examples));
        }

        foreach (var order in examples)
        {
            bool actual = Evaluate(candidate, order.Stock, order.Requested);
            if (actual != order.Expected)
            {
                throw new InvalidOperationException(
                    $"Stock {order.Stock}, requested {order.Requested}. " +
                    $"Expected {order.Expected}, got {actual}.");
            }
        }
    }
}
