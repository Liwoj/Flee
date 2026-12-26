using System.Globalization;
using Flee.PublicTypes;

namespace FormulaExamples;

public sealed class DispatchRule
{
    public sealed record Parcel(string Zone, int WeightKg);

    public static class Carrier
    {
        public static bool Serves(string zone) => zone == "A" || zone == "B";
    }

    private readonly ExpressionContext context = new();
    private readonly IGenericExpression<bool> rule;

    public DispatchRule(string formula)
    {
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(Carrier), "carrier");
        context.Variables.DefineVariable("parcel", typeof(Parcel));
        rule = context.CompileGeneric<bool>(formula);
    }

    public bool Accept(Parcel parcel)
    {
        context.Variables["parcel"] = parcel;
        return rule.Evaluate();
    }
}
