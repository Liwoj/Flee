using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class Compilation
{
    public static (int First, object Second) Compare()
    {
        #region Compare
        var context = new ExpressionContext();
        IGenericExpression<int> generic = context.CompileGeneric<int>("2 + 3");
        IDynamicExpression inferred = context.CompileDynamic("2 + 3");

        int first = generic.Evaluate();
        object second = inferred.Evaluate();
        #endregion
        return (first, second);
    }

    public static (object Converted, int Generic, object Inferred) Configure()
    {
        #region Configure
        var context = new ExpressionContext();
        context.Options.ResultType = typeof(double);

        var column = context.CompileDynamic("7 / 2");
        var count = context.CompileGeneric<int>("7 / 2");

        context.Options.ResultType = null;
        var flag = context.CompileDynamic("true");

        object converted = column.Evaluate(); // boxed Double
        int quantity = count.Evaluate();      // Int32
        #endregion
        return (converted, quantity, flag.Evaluate());
    }

    #region Divide
    public static T Divide<T>(string text)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("units", typeof(int));
        var expression = context.CompileGeneric<T>(text);

        context.Variables["units"] = 7;
        return expression.Evaluate();
    }
    #endregion

    public static (string Text, Type? ResultType, string[] Inputs) Inspect()
    {
        #region Inspect
        var context = new ExpressionContext();
        context.Variables["quantity"] = 3;
        context.Variables["price"] = 12m;

        var expression = context.CompileDynamic("quantity * price");
        string text = expression.Text;
        Type? resultType = expression.Info.ResultType;
        string[] inputs = expression.Info.GetReferencedVariables();
        #endregion
        return (text, resultType, inputs);
    }

    public static List<bool> CheckDiscounts(IEnumerable<decimal> amounts)
    {
        #region Discounts
        var context = new ExpressionContext();
        context.Variables.DefineVariable("amount", typeof(decimal));
        var eligible = context.CompileGeneric<bool>("amount >= 1000m");

        var decisions = new List<bool>();
        foreach (decimal amount in amounts)
        {
            context.Variables["amount"] = amount;
            decisions.Add(eligible.Evaluate());
        }
        #endregion
        return decisions;
    }
}
