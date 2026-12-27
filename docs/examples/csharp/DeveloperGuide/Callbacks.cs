using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class Callbacks
{
    #region Stock
    public static void BindStock(ExpressionContext context, Func<int> readStock,
        StringComparison comparison = StringComparison.Ordinal)
    {
        var inputs = context.Variables;
        inputs.ResolveVariableType += (_, e) =>
        {
            if (string.Equals(e.VariableName, "stock", comparison))
            {
                e.VariableType = typeof(int);
            }
        };
        inputs.ResolveVariableValue += (_, e) =>
        {
            if (string.Equals(e.VariableName, "stock", comparison))
            {
                e.VariableValue = readStock();
            }
        };
    }
    #endregion

    public static (bool, bool) CheckStock()
    {
        #region CheckStock
        var context = new ExpressionContext();
        int available = 7;
        BindStock(context, () => available);
        var enough = context.CompileGeneric<bool>("stock >= 10");

        bool before = enough.Evaluate(); // false
        available = 12;
        bool after = enough.Evaluate();  // true
        #endregion
        return (before, after);
    }

    #region Report
    public static Func<decimal> CompileProfit(IReadOnlyDictionary<string, decimal> snapshot)
    {
        var context = new ExpressionContext();
        var inputs = context.Variables;
        inputs.ResolveVariableType += (_, e) =>
        {
            if (e.VariableName is "revenue" or "expenses")
            {
                e.VariableType = typeof(decimal);
            }
        };
        inputs.ResolveVariableValue += (_, e) =>
        {
            if (e.VariableName is "revenue" or "expenses")
            {
                if (!snapshot.TryGetValue(e.VariableName, out var value))
                {
                    throw new KeyNotFoundException(e.VariableName);
                }

                e.VariableValue = value;
            }
        };

        var profit = context.CompileGeneric<decimal>("revenue - expenses");
        return profit.Evaluate;
    }
    #endregion

    #region Packs
    public static void BindPacks(ExpressionContext context)
    {
        var inputs = context.Variables;
        inputs.ResolveFunction += (_, e) =>
        {
            if (e.FunctionName == "packs" && e.ArgumentTypes.Length == 1
                && e.ArgumentTypes[0] == typeof(int))
            {
                e.ReturnType = typeof(int);
            }
        };
        inputs.InvokeFunction += (_, e) =>
        {
            if (e.FunctionName == "packs")
            {
                e.Result = (int)e.Arguments[0] / 3;
            }
        };
    }
    #endregion

    public static (int, int, int) Run()
    {
        #region Run
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        int available = 7;
        BindStock(context, () => available);
        BindPacks(context);

        var packs = context.CompileGeneric<int>("packs(stock)");
        int first = packs.Evaluate();  // 2
        available = 12;
        int second = packs.Evaluate(); // 4
        available = 0;
        int third = packs.Evaluate();  // 0
        #endregion
        return (first, second, third);
    }
}
