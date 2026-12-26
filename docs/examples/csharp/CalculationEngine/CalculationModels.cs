using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace FormulaExamples;

public static class CalculationModels
{
    public static (decimal, decimal) Single()
    {
        #region Single
        var context = new ExpressionContext();
        context.Variables["units"] = 2;
        var total = context.CompileGeneric<decimal>("units * 12m + 5m");
        #endregion
        decimal before = total.Evaluate();
        context.Variables["units"] = 3;
        return (before, total.Evaluate());
    }

    public static (decimal Before, decimal After, decimal Current, decimal Saved) Manual()
    {
        #region Manual
        var context = new ExpressionContext();
        context.Variables["units"] = 2;
        var subtotal = context.CompileGeneric<decimal>("units * 12m");
        context.Variables.Add("subtotal", subtotal);
        var total = context.CompileGeneric<decimal>("subtotal + 5m");
        #endregion
        #region Reevaluate
        decimal before = total.Evaluate(); // 29
        context.Variables["units"] = 3;
        decimal after = total.Evaluate();  // 41
        #endregion
        #region ExpressionOrResult
        context.Variables["current"] = subtotal;          // Evaluate on each formula read.
        context.Variables["saved"] = subtotal.Evaluate(); // Store 36m once.
        #endregion
        context.Variables["units"] = 4;
        var current = context.CompileGeneric<decimal>("current");
        var saved = context.CompileGeneric<decimal>("saved");
        return (before, after, current.Evaluate(), saved.Evaluate());
    }

    public sealed class Counter
    {
        public int Calls { get; private set; }

        public int Read()
        {
            Calls++;
            return 5;
        }
    }

    public static (int[] Calls, int Sum) OnDemand()
    {
        var counter = new Counter();
        var engine = new SimpleCalcEngine { Context = new ExpressionContext(counter) };
        engine.AddGeneric<int>("item", "Read()");
        int first = counter.Calls;
        engine.AddGeneric<int>("sum", "item + item");
        int second = counter.Calls;
        int sum = ((IGenericExpression<int>)engine["sum"]).Evaluate();
        return ([first, second, counter.Calls], sum);
    }

    public static (int[] Calls, int Sum) Stored()
    {
        var counter = new Counter();
        var context = new ExpressionContext(counter);
        var engine = new CalculationEngine();
        engine.Add("item", "Read()", context);
        int first = counter.Calls;
        engine.Add("sum", "item + item", context);
        int second = counter.Calls;
        int sum = engine.GetResult<int>("sum");
        int third = counter.Calls;
        engine.Recalculate("item");
        return ([first, second, third, counter.Calls], sum);
    }
}
