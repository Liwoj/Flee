using System.Text.Json;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class CalculationModelsTests
{
    private record Row(int? Simple, int Graph);
    private record Tables(Row[] Totals, Row[] Calls);

    private static Tables ReadTables() => JsonSerializer.Deserialize<Tables>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "engine-results.json")),
        JsonSerializerOptions.Web)!;

    [Test]
    public void FourModelsAgreeAfterRefresh()
    {
        var c = new ExpressionContext();
        CalculationEngine graph = OrderGraph.Build(c);
        decimal before = graph.GetResult<decimal>("total");
        c.Variables["units"] = 3;
        decimal stored = graph.GetResult<decimal>("total");
        graph.Recalculate("subtotal");
        decimal updated = graph.GetResult<decimal>("total");
        (decimal Before, decimal After) simple = LinkedOrder.Run();
        Assert.That(simple, Is.EqualTo((29m, 41m)));
        Assert.That(CalculationModels.Single(), Is.EqualTo(simple));
        (decimal Before, decimal After, decimal Current, decimal Saved) manual = CalculationModels.Manual();
        Assert.That((manual.Before, manual.After), Is.EqualTo(simple));
        Assert.That((manual.Current, manual.Saved), Is.EqualTo((48m, 36m)));
        Assert.That((before, updated), Is.EqualTo(simple));
        Row[] rows = ReadTables().Totals;
        Assert.That(rows.Select(r => r.Simple), Is.EqualTo(new decimal?[] { simple.Before, simple.After, null }));
        Assert.That(rows.Select(r => r.Graph), Is.EqualTo(new[] { before, stored, updated }));
    }

    [Test]
    public void RepeatedDependencyReads()
    {
        Row[] rows = ReadTables().Calls;
        (int[] Calls, int Sum) simple = CalculationModels.OnDemand();
        (int[] Calls, int Sum) graph = CalculationModels.Stored();
        Assert.That((simple.Sum, graph.Sum), Is.EqualTo((10, 10)));
        Assert.That(rows.Select(r => r.Simple), Is.EqualTo(simple.Calls.Select(i => (int?)i).Append(null)));
        Assert.That(rows.Select(r => r.Graph), Is.EqualTo(graph.Calls));
    }

    [Test]
    public void PreparedAndRegisteredInputsHaveDifferentLifetimes()
    {
        var engine = new SimpleCalcEngine();
        VariableCollection inputs = engine.Context.Variables;
        inputs["units"] = 2;
        engine.AddGeneric<decimal>("subtotal", "units * 12m");
        Assert.That(inputs.Count, Is.Zero);
        engine.AddDynamic("freight", "5m");
        var freight = (IDynamicExpression)engine["freight"];
        Assert.That(freight.Evaluate(), Is.TypeOf<decimal>().And.EqualTo(5m));
        engine.AddGeneric<decimal>("total", "subtotal + freight");
        var total = (IGenericExpression<decimal>)engine["total"];
        inputs["units"] = 3;
        Assert.That(total.Evaluate(), Is.EqualTo(29m));
        engine["subtotal"].Context.Variables["units"] = 3;
        Assert.That(total.Evaluate(), Is.EqualTo(41m));
        engine.Clear();
        Assert.That(engine["total"], Is.Null);
        Assert.That(engine["subtotal"], Is.Null);
        Assert.That(inputs["units"], Is.EqualTo(3));
        Assert.That(total.Evaluate(), Is.EqualTo(41m));
    }

    [Test]
    public void SameInputCanBeRegisteredSeparatelyOrLinked()
    {
        var engine = new SimpleCalcEngine();
        engine.Context.Variables["units"] = 2;
        engine.AddGeneric<int>("quantity", "units");
        engine.AddGeneric<int>("twice", "quantity * 2");
        engine.AddGeneric<int>("triple", "quantity * 3");
        engine["quantity"].Context.Variables["units"] = 4;
        Assert.That(((IGenericExpression<int>)engine["twice"]).Evaluate(), Is.EqualTo(8));
        Assert.That(((IGenericExpression<int>)engine["triple"]).Evaluate(), Is.EqualTo(12));
    }

    [Test]
    public void CaseSensitiveLinkingAndRegistryLookup()
    {
        var engine = new SimpleCalcEngine();
        engine.Context.Options.CaseSensitive = true;
        engine.AddGeneric<int>("subtotal", "24");
        engine.AddGeneric<int>("total", "subtotal + 5");
        Assert.That(engine["SUBTOTAL"], Is.SameAs(engine["subtotal"]));
        Assert.Throws<InvalidOperationException>(() => engine.AddGeneric<int>("other", "SUBTOTAL + 5"));
        Assert.Throws<InvalidOperationException>(() => engine.AddGeneric<int>("SUBTOTAL", "1"));
        Assert.That(engine["other"], Is.Null);
    }

    [Test]
    public void FailedRegistrationsPreservePendingInputsAndExistingRules()
    {
        var engine = new SimpleCalcEngine();
        engine.AddGeneric<int>("baseValue", "5");
        IExpression original = engine["baseValue"];
        engine.Context.Variables["units"] = 2;
        Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("bad", "unknown + 1"));
        Assert.Throws<InvalidOperationException>(() => engine.AddDynamic("baseValue", "7"));
        ExpressionCompileException? syntax = Assert.Throws<ExpressionCompileException>(() => engine.AddDynamic("bad", "1 +"));
        Assert.That(syntax!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        ExpressionCompileException? type = Assert.Throws<ExpressionCompileException>(() => engine.AddGeneric<int>("bad", "true"));
        Assert.That(type!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        Assert.That(engine["bad"], Is.Null);
        Assert.That(engine["baseValue"], Is.SameAs(original));
        Assert.That(engine.Context.Variables["units"], Is.EqualTo(2));
        engine.AddGeneric<int>("ok", "units + baseValue");
        Assert.That(((IGenericExpression<int>)engine["ok"]).Evaluate(), Is.EqualTo(7));
    }

    [Test]
    public void DivisionIsDeferredUntilEvaluation()
    {
        var engine = new SimpleCalcEngine();
        engine.AddGeneric<int>("zero", "12 / 0");
        var zero = (IGenericExpression<int>)engine["zero"];
        Assert.Throws<DivideByZeroException>(() => zero.Evaluate());
    }
}
