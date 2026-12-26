using System.Globalization;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class LinkedOrder
{
    public static (decimal Before, decimal After) Run()
    {
        var engine = new SimpleCalcEngine();
        engine.Context.Options.ParseCulture = CultureInfo.InvariantCulture;
        engine.Context.Variables["units"] = 2;
        engine.AddGeneric<decimal>("subtotal", "units * 12m");
        engine.AddDynamic("freight", "5m");
        engine.AddGeneric<decimal>("total", "subtotal + freight");

        var total = (IGenericExpression<decimal>)engine["total"];
        decimal before = total.Evaluate();
        engine["subtotal"].Context.Variables["units"] = 3;
        return (before, total.Evaluate());
    }
}
