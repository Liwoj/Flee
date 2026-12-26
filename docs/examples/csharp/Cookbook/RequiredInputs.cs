using System;
using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class RequiredInputs
{
    public static string[] Discover(string text)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("rush", typeof(bool));
        context.Variables.DefineVariable("standard", typeof(decimal));
        context.Variables.DefineVariable("express", typeof(decimal));
        context.Variables.DefineVariable("insurance", typeof(decimal));
        context.Variables.DefineVariable("discount", typeof(decimal));

        var rule = context.CompileGeneric<decimal>(text);
        string[] names = rule.Info.GetReferencedVariables();
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }
}
