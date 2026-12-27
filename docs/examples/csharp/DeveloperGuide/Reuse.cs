using System.Collections.Generic;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class Reuse
{
    public static int Recompile(IEnumerable<decimal> amounts)
    {
        #region Recompile
        int accepted = 0;
        foreach (decimal amount in amounts)
        {
            var context = new ExpressionContext();
            context.Variables["amount"] = amount;
            var rule = context.CompileGeneric<bool>("amount >= 1000m");
            if (rule.Evaluate())
            {
                accepted++;
            }
        }
        #endregion
        return accepted;
    }

    public static int CompileOnce(IEnumerable<decimal> amounts)
    {
        #region Once
        var context = new ExpressionContext();
        context.Variables.DefineVariable("amount", typeof(decimal));
        var rule = context.CompileGeneric<bool>("amount >= 1000m");

        int accepted = 0;
        foreach (decimal amount in amounts)
        {
            context.Variables["amount"] = amount;
            if (rule.Evaluate())
            {
                accepted++;
            }
        }
        #endregion
        return accepted;
    }

    public static (decimal, decimal, decimal) Prices()
    {
        #region Prices
        var worker = new PricingEvaluator();
        var rule = new PricingRule("sale", 1, "amount * 0.90m");
        decimal first = worker.Evaluate(rule, 100m);  // 90
        decimal second = worker.Evaluate(rule, 200m); // 180

        var revised = new PricingRule("sale", 2, "amount * 0.80m");
        decimal third = worker.Evaluate(revised, 200m); // 160
        #endregion
        return (first, second, third);
    }
}

#region Locked
public sealed class SharedPricing
{
    private readonly object gate = new();
    private readonly PricingEvaluator evaluator = new();

    public decimal Evaluate(PricingRule rule, decimal amount)
    {
        lock (gate)
        {
            return evaluator.Evaluate(rule, amount);
        }
    }
}
#endregion
