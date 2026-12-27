using System.Globalization;
using System.Text.Json;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class OrderBatchTests
{
    public record Scenario(string Stage, string? Name, string? Expression, string? Error,
        string? Reason, bool Preserved);
    private record Examples(FormulaDefinition[] Definitions, Scenario[] Cases);
    private static readonly Examples Data = JsonSerializer.Deserialize<Examples>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "batch.json")), JsonSerializerOptions.Web)!;

    private static IEnumerable<Scenario> Cases => Data.Cases;

    private static ExpressionContext Inputs()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["units"] = 2;
        return context;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LoadAndRefresh(bool reverse)
    {
        IEnumerable<FormulaDefinition> definitions = reverse ? Data.Definitions.Reverse() : Data.Definitions;
        var active = OrderBatch.Build(definitions, 2);
        Assert.That(active.Engine.Count, Is.EqualTo(5));
        Assert.That(active.Engine.GetResult<decimal>("payable"), Is.EqualTo(35.09m));
        active.Context.Variables["units"] = 3;
        active.Engine.Recalculate("subtotal");
        Assert.That(active.Engine.GetResult<decimal>("payable"), Is.EqualTo(49.61m));
    }

    [TestCaseSource(nameof(Cases))]
    public void LoadOnExistingEngine(Scenario row)
    {
        ExpressionContext context = Inputs();
        var engine = new CalculationEngine();
        engine.Add("existing", "42", context);
        BatchLoader loader = engine.CreateBatchLoader();
        Exception? error = null;
        bool loading = false;
        try
        {
            if (row.Name != null)
            {
                loader.Add("subtotal", "units * 12m", context);
                loader.Add(row.Name, row.Expression!, context);
            }
            loading = true;
            engine.BatchLoad(loader);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        Assert.That(error?.GetType().Name, Is.EqualTo(row.Error));
        string stage = error switch
        {
            _ when !loading => "Collect",
            CircularReferenceException => "Sort",
            BatchLoadCompileException => "Compile",
            DivideByZeroException => "Evaluate",
            null when row.Name == null => "Empty batch",
            _ => "Unexpected"
        };
        Assert.That(stage, Is.EqualTo(row.Stage));
        if (!loading && error is ExpressionCompileException)
        {
            Assert.That(loader.Contains(row.Name!), Is.False);
        }

        if (error is BatchLoadCompileException wrapper)
        {
            Assert.That(wrapper.AtomName, Is.EqualTo(row.Name));
            Assert.That(wrapper.ExpressionText, Is.EqualTo(row.Expression));
            Assert.That(wrapper.InnerException, Is.TypeOf<ExpressionCompileException>());
            error = wrapper.InnerException;
        }
        Assert.That((error as ExpressionCompileException)?.Reason.ToString(), Is.EqualTo(row.Reason));
        Assert.That(engine.Count, Is.EqualTo(row.Preserved ? 1 : 0));
        Assert.That(engine.Contains("existing"), Is.EqualTo(row.Preserved));
        if (row.Preserved)
        {
            Assert.That(engine.GetResult<int>("existing"), Is.EqualTo(42));
        }
    }

    [Test]
    public void CandidateMustLoadAndPassValidationBeforeReplacement()
    {
        var active = OrderBatch.Build(Data.Definitions, 2);
        void Replace(IEnumerable<FormulaDefinition> definitions)
        {
            var candidate = OrderBatch.Build(definitions, 3);
            if (!candidate.Engine.Contains("payable"))
            {
                throw new InvalidOperationException("Missing payable");
            }

            active = candidate;
        }
        Assert.Throws<InvalidOperationException>(() => Replace([]));
        Assert.Throws<CircularReferenceException>(() =>
            Replace([new("subtotal", "total - freight"), new("total", "subtotal + freight"), new("freight", "5m")]));
        Assert.Throws<BatchLoadCompileException>(() => Replace([new("total", "missing + 1m")]));
        Assert.Throws<DivideByZeroException>(() => Replace([new("total", "units / 0m")]));
        Assert.That(active.Context.Variables["units"], Is.EqualTo(2));
        Assert.That(active.Engine.GetResult<decimal>("payable"), Is.EqualTo(35.09m));
        Replace(Data.Definitions);
        Assert.That(active.Engine.GetResult<decimal>("payable"), Is.EqualTo(49.61m));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ContainsChecksRegisteredNamesOnly(bool caseSensitive)
    {
        ExpressionContext context = Inputs();
        context.Options.CaseSensitive = caseSensitive;
        BatchLoader loader = new CalculationEngine().CreateBatchLoader();
        loader.Add("total", "subtotal + freight", context);
        Assert.That(loader.Contains("total"), Is.True);
        Assert.That(loader.Contains("TOTAL"), Is.True);
        Assert.That(loader.Contains("subtotal"), Is.False);
        loader.Add("subtotal", "12m", context);
        Assert.That(loader.Contains("subtotal"), Is.True);
        Assert.Throws<ArgumentException>(() => loader.Add("SUBTOTAL", "1m", context));
    }

    [Test]
    public void RepeatedLoadsReplaceTheGraphWithCurrentValues()
    {
        ExpressionContext context = Inputs();
        var engine = new CalculationEngine();
        engine.Add("existing", "42", context);
        BatchLoader loader = engine.CreateBatchLoader();
        loader.Add("total", "subtotal + freight", context);
        loader.Add("freight", "5m", context);
        loader.Add("subtotal", "units * 12m", context);
        context.Variables["units"] = 3;
        engine.BatchLoad(loader);
        Assert.That(engine.Contains("existing"), Is.False);
        Assert.That(engine.GetResult<decimal>("subtotal"), Is.EqualTo(36m));
        Assert.That(engine.GetResult<decimal>("total"), Is.EqualTo(41m));
        context.Variables["units"] = 4;
        engine.BatchLoad(loader);
        Assert.That(engine.GetResult<decimal>("total"), Is.EqualTo(53m));
    }
}
