using System.Text.Json;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class OrderGraphTests
{
    private record Refresh(string[]? Roots, decimal Subtotal, decimal Total);
    private record Node(string Name, string Formula, decimal Initial, decimal Updated, bool Retained);
    private record Recovery(int Units, string Step, decimal Subtotal, decimal Ratio);
    private record Tables(Refresh[] Refresh, Node[] Nodes, Recovery[] Recovery);

    private static Tables ReadTables() => JsonSerializer.Deserialize<Tables>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "graph-results.json")), JsonSerializerOptions.Web)!;

    [Test]
    public void DirectEvaluationReadsStoredPrecedentsWithoutUpdatingThem() =>
        Assert.That(OrderGraph.ReadDirectly(), Is.EqualTo((36m, 24m, 29m)));

    [Test]
    public void ReadStoredResults()
    {
        CalculationEngine g = OrderGraph.Build(new ExpressionContext());
        Assert.That(g.GetResult<decimal>("total"), Is.EqualTo(29m));
        Assert.That(g.GetResult("total"), Is.TypeOf<decimal>().And.EqualTo(29m));
        Assert.Throws<ArgumentException>(() => g.GetResult<double>("total"));
        Assert.Throws<ArgumentException>(() => g.GetResult<object>("total"));
        g.Add("missing", "null", new ExpressionContext());
        Assert.That(g.GetResult<string?>("missing"), Is.Null);
        Assert.That(g.GetResult<int?>("missing"), Is.Null);
        Assert.Throws<ArgumentException>(() => g.GetResult<int>("missing"));
    }

    [Test]
    public void RootSelection()
    {
        Refresh[] rows = ReadTables().Refresh;
        Assert.That(rows, Has.Length.EqualTo(6));
        foreach (Refresh row in rows)
        {
            var c = new ExpressionContext();
            CalculationEngine g = OrderGraph.Build(c);
            var visits = new List<string>();
            g.NodeRecalculated += (_, e) => visits.Add(e.Name);
            c.Variables["units"] = 3;
            if (row.Roots != null)
            {
                g.Recalculate(row.Roots);
            }

            Assert.That(g.GetResult<decimal>("subtotal"), Is.EqualTo(row.Subtotal));
            Assert.That(g.GetResult<decimal>("total"), Is.EqualTo(row.Total));
            if (row.Roots == null)
            {
                Assert.That(visits, Is.Empty);
            }
            else
            {
                Assert.That(visits.Count(n => n == "total"), Is.EqualTo(1));
                Assert.That(visits.Last(), Is.EqualTo("total"));
                Assert.That(visits.Distinct().Count(), Is.EqualTo(visits.Count));
                Assert.That(visits.Contains("freight"), Is.EqualTo(row.Roots.Length == 0 || row.Roots.Contains("freight")));
            }
        }
    }

    [Test]
    public void EventsFollowDependenciesAndReuseTheArgument()
    {
        Node[] nodes = ReadTables().Nodes;
        List<(string Name, object Result)> changes = OrderGraph.Refresh();
        Assert.That(changes.Select(x => x.Name), Is.EqualTo(new[] { "subtotal", "total", "tax", "payable" }));
        foreach ((string Name, object Result) change in changes)
        {
            Assert.That(change.Result, Is.EqualTo(nodes.Single(n => n.Name == change.Name).Updated));
        }

        CalculationEngine g = OrderGraph.Build(new ExpressionContext());
        var args = new List<object>();
        g.NodeRecalculated += (_, e) => args.Add(e);
        g.Recalculate("subtotal");
        Assert.That(args, Has.Count.EqualTo(2));
        Assert.That(args[1], Is.SameAs(args[0]));
    }

    [Test]
    public void GraphQueriesAndRemoval()
    {
        var c = new ExpressionContext();
        CalculationEngine g = OrderGraph.Build(c);
        OrderGraph.AddTax(g, c);
        Node[] nodes = ReadTables().Nodes;
        Assert.That(g.Count, Is.EqualTo(5));
        Assert.That(nodes, Has.Length.EqualTo(g.Count));
        foreach (Node row in nodes)
        {
            Assert.That(g.GetExpression(row.Name).Text, Is.EqualTo(row.Formula));
            Assert.That(g.GetResult<decimal>(row.Name), Is.EqualTo(row.Initial));
        }
        Assert.That(g.GetPrecedents("total"), Is.EquivalentTo(new[] { "subtotal", "freight" }));
        Assert.That(g.GetDependents("subtotal"), Is.EqualTo(new[] { "total" }));
        Assert.That(g.GetPrecedents("payable"), Is.EquivalentTo(new[] { "total", "tax" }));
        Assert.That(g.GetDependents("total"), Is.EquivalentTo(new[] { "tax", "payable" }));
        Assert.That(g.HasPrecedents("subtotal"), Is.False);
        Assert.That(g.HasDependents("total"), Is.True);
        Assert.That(OrderGraph.Downstream(g, "subtotal"), Is.EquivalentTo(new[] { "total", "tax", "payable" }));
        c.Variables["units"] = 3;
        g.Recalculate("subtotal");
        foreach (Node row in nodes)
        {
            Assert.That(g.GetResult<decimal>(row.Name), Is.EqualTo(row.Updated));
        }

        Assert.That(g.Remove("subtotal"), Is.True);
        foreach (Node row in nodes)
        {
            Assert.That(g.Contains(row.Name), Is.EqualTo(row.Retained));
        }

        Assert.That(g.Count, Is.EqualTo(1));
        Assert.That(g.GetResult<decimal>("freight"), Is.EqualTo(5m));
        g.Clear();
        Assert.That(g.Count, Is.Zero);
        Assert.That(c.Variables["units"], Is.EqualTo(3));
    }

    [Test]
    public void InputNamesAreNotNodes()
    {
        CalculationEngine g = OrderGraph.Build(new ExpressionContext());
        Assert.That(g.Contains("units"), Is.False);
        Assert.That(g.GetPrecedents("units"), Is.Empty);
        Assert.That(g.GetDependents("units"), Is.Empty);
        Assert.That(g.HasPrecedents("units"), Is.False);
        Assert.That(g.HasDependents("units"), Is.False);
        Assert.Throws<ArgumentException>(() => g.GetResult("units"));
        Assert.Throws<ArgumentException>(() => g.GetExpression("units"));
        Assert.Throws<ArgumentException>(() => g.Recalculate("units"));
        Assert.That(g.Remove("units"), Is.False);
    }

    [Test]
    public void FailedAddRemovesOnlyTheNewNode()
    {
        var c = new ExpressionContext();
        CalculationEngine g = OrderGraph.Build(c);
        Assert.Throws<DivideByZeroException>(() => g.Add("invalid", "12 / 0", c));
        Assert.Throws<ExpressionCompileException>(() => g.Add("invalid", "subtotal and true", c));
        Assert.That(g.Contains("invalid"), Is.False);
        Assert.That(g.Count, Is.EqualTo(3));
        Assert.That(g.GetResult<decimal>("total"), Is.EqualTo(29m));
    }

    [Test]
    public void ThrowingHandlerStopsTheRefreshAfterTheCurrentWrite()
    {
        var c = new ExpressionContext();
        CalculationEngine g = OrderGraph.Build(c);
        var failure = new InvalidOperationException();
        g.NodeRecalculated += (_, _) => throw failure;
        c.Variables["units"] = 3;
        Assert.That(Assert.Throws<InvalidOperationException>(() => g.Recalculate("subtotal")), Is.SameAs(failure));
        Assert.That(g.GetResult<decimal>("subtotal"), Is.EqualTo(36m));
        Assert.That(g.GetResult<decimal>("total"), Is.EqualTo(29m));
    }

    [Test]
    public void FailedRefreshAndRecovery()
    {
        var c = new ExpressionContext();
        CalculationEngine g = OrderGraph.Build(c);
        g.Add("ratio", "120m / subtotal", c);
        Recovery[] rows = ReadTables().Recovery;
        Assert.That(rows, Has.Length.EqualTo(3));
        for (int i = 0; i < rows.Length; i++)
        {
            Recovery row = rows[i];
            c.Variables["units"] = row.Units;
            if (i == 1)
            {
                Assert.Throws<DivideByZeroException>(() => g.Recalculate("subtotal"));
            }

            if (i == 2)
            {
                g.Recalculate();
            }

            Assert.That(g.GetResult<decimal>("subtotal"), Is.EqualTo(row.Subtotal));
            Assert.That(g.GetResult<decimal>("ratio"), Is.EqualTo(row.Ratio));
        }
    }
}
