using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class Configuration
{
    #region Defaults
    public static ExpressionContext CreatePricingContext()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.CaseSensitive = true;
        context.Options.Checked = true;
        context.Imports.AddType(typeof(RetailPricing), "pricing");
        context.Variables.DefineVariable("amount", typeof(decimal));
        return context;
    }
    #endregion

    #region CustomParser
    public static ExpressionContext Create()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.Checked = true;
        context.Options.CaseSensitive = true;

        var parser = context.ParserOptions;
        parser.DecimalSeparator = ',';
        parser.FunctionArgumentSeparator = ';';
        parser.DateTimeFormat = "yyyy-MM-dd";
        parser.RecreateParser();
        return context;
    }
    #endregion

    public static (IGenericExpression<int> First, IGenericExpression<int> Second) CompileBoth()
    {
        #region Overflow
        var context = Create();
        context.Variables["Count"] = int.MaxValue;
        var first = context.CompileGeneric<int>("Count + 1");

        context.Options.Checked = false;
        var second = context.CompileGeneric<int>("Count + 1");
        #endregion
        return (first, second);
    }
}
