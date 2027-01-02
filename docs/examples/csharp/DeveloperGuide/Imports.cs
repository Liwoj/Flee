using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

#region Pricing
public static class RetailPricing
{
    public static decimal FreeShippingThreshold => 500m;

    public static decimal Discount(decimal amount) =>
        amount >= 1000m ? amount * 0.10m : 0m;

    public static decimal Shipping(decimal amount) =>
        amount >= FreeShippingThreshold ? 0m : 49m;
}
#endregion

#region Wholesale
public static class WholesalePricing
{
    public static decimal Discount(decimal amount) => amount * 0.15m;
}

#endregion

public static class Imports
{
    #region Area
    public static double Area(double radius)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(Math), "math");
        context.Variables.DefineVariable("radius", typeof(double));

        var area = context.CompileGeneric<double>("math.PI * radius ^ 2");
        context.Variables["radius"] = radius;
        return area.Evaluate();
    }
    #endregion

    #region PriceOrder
    public static Func<decimal, decimal> CompilePrice()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(RetailPricing), "pricing");
        context.Variables.DefineVariable("amount", typeof(decimal));

        var total = context.CompileGeneric<decimal>(
            "amount - pricing.Discount(amount) + pricing.Shipping(amount)");
        return amount =>
        {
            context.Variables["amount"] = amount;
            return total.Evaluate();
        };
    }
    #endregion

    public static ExpressionContext SelectedMethods()
    {
        #region SelectedMethods
        var context = new ExpressionContext();
        context.Imports.AddMethod(nameof(Math.Sqrt), typeof(Math), "math");

        var abs = typeof(Math).GetMethod(nameof(Math.Abs), new[] { typeof(int) })
            ?? throw new MissingMethodException("Math.Abs(int)");
        context.Imports.AddMethod(abs, "math");
        #endregion
        return context;
    }

    public static ExpressionContext SeparateNames()
    {
        #region SeparateNames
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(RetailPricing), "retail");
        context.Imports.AddType(typeof(WholesalePricing), "wholesale");
        context.Variables["amount"] = 1200m;
        #endregion
        return context;
    }

    public static DateTime CastImportedType()
    {
        #region CastImportedType
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.RootImport.Add(new TypeImport(typeof(DateTime), useTypeNameAsNamespace: true));
        context.Variables.DefineVariable("value", typeof(object));
        context.Variables["value"] = new DateTime(2026, 1, 1);

        var expression = context.CompileGeneric<DateTime>("cast(value, DateTime)");
        DateTime result = expression.Evaluate(); // January 1, 2026
        #endregion
        return result;
    }

    public static ExpressionContext Nested()
    {
        #region Nested
        var context = new ExpressionContext();
        var tools = new NamespaceImport("tools");
        var math = new TypeImport(typeof(Math), useTypeNameAsNamespace: true);
        tools.Add(math);
        context.Imports.RootImport.Add(tools);

        var expression = context.CompileGeneric<int>("tools.Math.Abs(-2)");
        int result = expression.Evaluate(); // 2
        #endregion
        return context;
    }

    public static (ExpressionContext Context, double Result) ClearImports()
    {
        #region Clear
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Math), "math");
        var root = context.Imports.RootImport;
        var expression = context.CompileGeneric<double>("math.Sqrt(81)");

        root.Clear();
        double result = expression.Evaluate(); // Still 9
        #endregion
        return (context, result);
    }
}
