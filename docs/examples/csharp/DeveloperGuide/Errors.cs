using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

#region Rule
public sealed class ShippingRule
{
    private readonly ExpressionContext context = new();
    private readonly IGenericExpression<int> expression;

    public ShippingRule(string formula)
    {
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("boxes", typeof(int));
        expression = context.CompileGeneric<int>(formula);
    }

    public int Evaluate(int boxes)
    {
        context.Variables["boxes"] = boxes;
        return expression.Evaluate();
    }
}
#endregion

public static class Errors
{
    #region Load
    public static ShippingRule? Load(string formula, Action<string> report)
    {
        try
        {
            return new ShippingRule(formula);
        }
        catch (ExpressionCompileException error)
        {
            report(Describe(error.Reason));
            return null;
        }
    }
    #endregion

    #region Highlight
    public static void Check(string formula, Action<int, int> select, Action<string> report)
    {
        try
        {
            _ = new ShippingRule(formula);
        }
        catch (ExpressionCompileException error)
        {
            ExpressionDiagnostic first = error.Diagnostics[0];
            if (first.Offset is int offset && first.Length is int length)
            {
                select(offset, length);
            }

            report(first.Message);
        }
    }
    #endregion

    #region Describe
    public static string Describe(CompileExceptionReason reason) => reason switch
    {
        CompileExceptionReason.SyntaxError => "The formula contains invalid syntax.",
        CompileExceptionReason.UndefinedName => "The formula references an unknown name.",
        CompileExceptionReason.TypeMismatch => "The formula uses incompatible types.",
        _ => "The formula could not be compiled."
    };
    #endregion

    #region Evaluate
    public static int? Calculate(ShippingRule rule, int boxes, Action<string> report)
    {
        try
        {
            return rule.Evaluate(boxes);
        }
        catch (DivideByZeroException)
        {
            report("Cannot divide by zero.");
            return null;
        }
    }
    #endregion

    public static (int?, int?) Retry(Action<string> report)
    {
        #region Retry
        var rule = new ShippingRule("12 / boxes");
        int? failed = Calculate(rule, 0, report);    // null
        int? corrected = Calculate(rule, 3, report); // 4
        #endregion
        return (failed, corrected);
    }
}

#region Discount
public static class DiscountRules
{
    public static decimal Discount(decimal amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        return amount * 0.1m;
    }
}
#endregion
