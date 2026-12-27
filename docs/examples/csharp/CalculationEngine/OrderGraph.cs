using System.Collections.Generic;
using System.Globalization;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class OrderGraph
{
    #region Build
    public static CalculationEngine Build(ExpressionContext context)
    {
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["units"] = 2;
        var engine = new CalculationEngine();
        engine.Add("subtotal", "units * 12m", context);
        engine.Add("freight", "5m", context);
        engine.Add("total", "subtotal + freight", context);
        return engine;
    }
    #endregion

    #region Extend
    public static void AddTax(CalculationEngine engine, ExpressionContext context)
    {
        engine.Add("tax", "total * 0.21m", context);
        engine.Add("payable", "total + tax", context);
    }
    #endregion

    public static (decimal Direct, decimal Stored, decimal Total) ReadDirectly()
    {
        #region Direct
        var context = new ExpressionContext();
        var engine = Build(context);
        context.Variables["units"] = 3;

        var subtotal = (IDynamicExpression)engine.GetExpression("subtotal");
        var total = (IDynamicExpression)engine.GetExpression("total");
        decimal direct = (decimal)subtotal.Evaluate();          // 36
        decimal stored = engine.GetResult<decimal>("subtotal"); // 24
        decimal dependent = (decimal)total.Evaluate();          // 29
        #endregion
        return (direct, stored, dependent);
    }

    public static List<(string Name, object Result)> Refresh()
    {
        #region Events
        var context = new ExpressionContext();
        var engine = Build(context);
        AddTax(engine, context);

        var changes = new List<(string Name, object Result)>();
        engine.NodeRecalculated += (_, e) => changes.Add((e.Name, e.Result));

        context.Variables["units"] = 3;
        engine.Recalculate("subtotal");
        #endregion
        return changes;
    }

    #region Downstream
    public static HashSet<string> Downstream(CalculationEngine engine, string name)
    {
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>(engine.GetDependents(name));
        while (pending.Count > 0)
        {
            var next = pending.Pop();
            if (!seen.Add(next))
            {
                continue;
            }

            foreach (var child in engine.GetDependents(next))
            {
                pending.Push(child);
            }
        }
        return seen;
    }
    #endregion
}
