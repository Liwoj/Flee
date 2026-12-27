using System.Threading.Tasks;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ReuseExamplesTests
{
    [Test]
    public void ReuseProducesTheSameDecisions()
    {
        decimal[] amounts = [999m, 1000m, 1200m, 50m];
        Assert.That(Reuse.Recompile(amounts), Is.EqualTo(2));
        Assert.That(Reuse.CompileOnce(amounts), Is.EqualTo(2));
        Assert.That(Reuse.Prices(), Is.EqualTo((90m, 180m, 160m)));
    }

    [Test]
    public void RepeatedCompilationResolvesNamesAgain()
    {
        var c = new ExpressionContext();
        int resolutions = 0;
        c.Variables.ResolveVariableType += (_, e) =>
        {
            resolutions++;
            e.VariableType = typeof(int);
        };
        c.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7;
        for (int i = 0; i < 2; i++)
        {
            int previous = resolutions;
            IGenericExpression<int> expression = c.CompileGeneric<int>("stock");
            Assert.That(resolutions, Is.GreaterThan(previous));
            previous = resolutions;
            Assert.That(expression.Evaluate(), Is.EqualTo(7));
            Assert.That(resolutions, Is.EqualTo(previous));
            c.CompileDynamic("stock");
            Assert.That(resolutions, Is.GreaterThan(previous));
        }
    }

    [Test]
    public void CacheHonorsRuleIdentityAndPreservesPreviousEntryOnFailure()
    {
        var worker = new PricingEvaluator();
        var rule = new PricingRule("sale", 1, "amount * 0.90m");
        IGenericExpression<decimal> first = worker.GetOrCompile(rule);
        Assert.That(worker.GetOrCompile(rule with { }), Is.SameAs(first));
        Assert.That(worker.GetOrCompile(rule with { Id = "other" }), Is.Not.SameAs(first));
        Assert.Throws<ExpressionCompileException>(() =>
            worker.Evaluate(rule with { Revision = 2, Formula = "amount +" }, 100m));
        Assert.That(worker.GetOrCompile(rule), Is.SameAs(first));
        PricingRule current = rule with { Revision = 2 };
        IGenericExpression<decimal> second = worker.GetOrCompile(current);
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(worker.GetOrCompile(current with { Formula = "amount" }), Is.Not.SameAs(second));
    }

    [Test]
    public void CapacityOnlyClearsOnANewId()
    {
        var worker = new PricingEvaluator();
        var first = new PricingRule("first", 1, "amount");
        IGenericExpression<decimal> cached = worker.GetOrCompile(first);
        for (int i = 1; i < 64; i++)
        {
            worker.GetOrCompile(first with { Id = $"rule-{i}" });
        }

        worker.GetOrCompile(first with { Id = "rule-1", Revision = 2 });
        Assert.That(worker.GetOrCompile(first), Is.SameAs(cached));
        worker.GetOrCompile(first with { Id = "new" });
        Assert.That(worker.GetOrCompile(first), Is.Not.SameAs(cached));
    }

    [Test]
    public void TextAloneDoesNotIdentifyACompilation()
    {
        var c = new ExpressionContext();
        IDynamicExpression integer = c.CompileDynamic("7 / 2");
        c.Options.IntegersAsDoubles = true;
        IDynamicExpression fractional = c.CompileDynamic("7 / 2");
        Assert.That(integer.Evaluate(), Is.TypeOf<int>().And.EqualTo(3));
        Assert.That(fractional.Evaluate(), Is.TypeOf<double>().And.EqualTo(3.5d));
    }

    [Test]
    public void WorkersHaveSeparateInputs()
    {
        var rule = new PricingRule("identity", 1, "amount");
        IGenericExpression<decimal> a = new PricingEvaluator().GetOrCompile(rule);
        IGenericExpression<decimal> b = new PricingEvaluator().GetOrCompile(rule);
        var copy = (IGenericExpression<decimal>)a.Clone();
        a.Context.Variables["amount"] = 100m;
        b.Context.Variables["amount"] = 200m;
        copy.Context.Variables["amount"] = 300m;
        Assert.That((a.Evaluate(), b.Evaluate(), copy.Evaluate()), Is.EqualTo((100m, 200m, 300m)));
    }

    [Test]
    public void LockingOnlyEvaluationAllowsAnOverwrittenInput()
    {
        object gate = new object();
        var rule = new PricingRule("identity", 1, "amount");
        var worker = new PricingEvaluator();
        IGenericExpression<decimal> a = worker.GetOrCompile(rule);
        IGenericExpression<decimal> b = worker.GetOrCompile(rule);
        // Replay a valid interleaving deterministically.
        a.Context.Variables["amount"] = 100m;
        b.Context.Variables["amount"] = 200m;
        lock (gate)
        {
            Assert.That(a.Evaluate(), Is.EqualTo(200m));
        }

        lock (gate)
        {
            Assert.That(b.Evaluate(), Is.EqualTo(200m));
        }
    }

    [Test]
    public void SharedPricingSerializesCompleteCalls()
    {
        var shared = new SharedPricing();
        var rule = new PricingRule("sale", 1, "amount * 0.90m");
        decimal[] results = new decimal[100];
        Parallel.For(0, results.Length, i => results[i] = shared.Evaluate(rule, i));
        Assert.That(results, Is.EqualTo(Enumerable.Range(0, results.Length).Select(i => i * 0.90m)));
    }

    [TestCase(3, 51L, 87L)]
    [TestCase(10000, 170000L, 600110000L)]
    public void TimingChecksums(int count, long fixedSum, long sum)
    {
        Timing.Sample sample = Timing.Measure(count);
        Assert.That((sample.FixedSum, sample.Sum), Is.EqualTo((fixedSum, sum)));
    }
}
