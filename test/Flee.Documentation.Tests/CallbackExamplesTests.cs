using System.Globalization;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class CallbackExamplesTests
{
    [Test]
    public void StockReadsTheCurrentValue() =>
        Assert.That(Callbacks.CheckStock(), Is.EqualTo((false, true)));

    [Test]
    public void ReportBindsBeforeValuesArrive()
    {
        var values = new Dictionary<string, decimal>();
        Func<decimal> profit = Callbacks.CompileProfit(values);
        Assert.Throws<KeyNotFoundException>(() => profit());
        values["revenue"] = 120000m;
        values["expenses"] = 85000m;
        Assert.That(profit(), Is.EqualTo(35000m));
        values["expenses"] = 90000m;
        Assert.That(profit(), Is.EqualTo(30000m));
    }

    private static void Undefined(ExpressionContext context, string text)
    {
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(text));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [TestCase("packs()", null)]
    [TestCase("packs(1.5)", null)]
    [TestCase("packs(\"7\")", null)]
    [TestCase("packs(7, 3)", null)]
    [TestCase("packs(7)", 2)]
    [TestCase("packs(12)", 4)]
    public void Signatures(string text, int? expected)
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        Callbacks.BindPacks(c);
        if (expected is null)
        {
            Undefined(c, text);
        }
        else
        {
            Assert.That(c.CompileGeneric<int>(text).Evaluate(), Is.EqualTo(expected));
        }
    }

    [Test]
    public void BindingPrecedesExecution()
    {
        var c = new ExpressionContext();
        var events = new List<string>();
        Callbacks.BindStock(c, () => 7);
        Callbacks.BindPacks(c);
        c.Variables.ResolveVariableType += (_, _) => events.Add("type");
        c.Variables.ResolveFunction += (_, _) => events.Add("signature");
        c.Variables.ResolveVariableValue += (_, _) => events.Add("value");
        c.Variables.InvokeFunction += (_, _) => events.Add("call");
        IGenericExpression<int> expression = c.CompileGeneric<int>("packs(stock)");
        Assert.That(events, Is.EqualTo(new[] { "type", "signature" }));
        events.Clear();
        Assert.That(expression.Evaluate(), Is.EqualTo(2));
        Assert.That(events, Is.EqualTo(new[] { "value", "call" }));
    }

    // Observations about these expressions, not a general invocation-count guarantee.
    [TestCase("stock", 1, 1)]
    [TestCase("stock + stock", 2, 2)]
    [TestCase("false and stock > 0", 1, 0)]
    public void Reads(string text, int resolutions, int reads)
    {
        var c = new ExpressionContext();
        int types = 0, values = 0;
        Callbacks.BindStock(c, () => ++values);
        c.Variables.ResolveVariableType += (_, _) => types++;
        IDynamicExpression expression = c.CompileDynamic(text);
        Assert.That((types, values), Is.EqualTo((resolutions, 0)));
        expression.Evaluate();
        Assert.That(values, Is.EqualTo(reads));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RegistrationWinsEvenAfterCompilation(bool before)
    {
        var c = new ExpressionContext();
        Callbacks.BindStock(c, () => 7);
        if (before)
        {
            c.Variables["stock"] = 12;
        }

        IGenericExpression<int> expression = c.CompileGeneric<int>("stock");
        if (!before)
        {
            c.Variables["stock"] = 12;
        }

        Assert.That(expression.Evaluate(), Is.EqualTo(12));
        c.Variables.Remove("stock");
        Assert.That(expression.Evaluate(), Is.EqualTo(7));
    }

    [Test]
    public void ImportedMethodTakesPrecedence()
    {
        var c = new ExpressionContext();
        c.Imports.AddType(typeof(Math));
        int resolutions = 0;
        c.Variables.ResolveFunction += (_, e) => { resolutions++; e.ReturnType = typeof(int); };
        c.Variables.InvokeFunction += (_, e) => e.Result = 42;
        Assert.That(c.CompileDynamic("Abs(-3)").Evaluate(), Is.EqualTo(3));
        Undefined(c, "Abs(true)");
        Assert.That(resolutions, Is.Zero);
        Assert.That(c.CompileDynamic("custom(3)").Evaluate(), Is.EqualTo(42));
    }

    [Test]
    public void HandlerControlsSpelling()
    {
        var exact = new ExpressionContext();
        Callbacks.BindStock(exact, () => 7);
        Undefined(exact, "STOCK");
        var insensitive = new ExpressionContext();
        Callbacks.BindStock(insensitive, () => 7, StringComparison.OrdinalIgnoreCase);
        Assert.That(insensitive.CompileGeneric<int>("STOCK").Evaluate(), Is.EqualTo(7));
    }

    [TestCase("stock")]
    [TestCase("packs(7)")]
    public void MissingAndIncompatibleResults(string text)
    {
        var c = new ExpressionContext();
        Undefined(c, text);
        c.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
        c.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
        IGenericExpression<int> expression = c.CompileGeneric<int>(text);
        Assert.That(expression.Evaluate(), Is.Zero);
        c.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 7m;
        c.Variables.InvokeFunction += (_, e) => e.Result = 2m;
        Assert.Throws<ArgumentException>(() => expression.Evaluate());
    }

    [TestCase("ResolveVariableType", true)]
    [TestCase("ResolveFunction", true)]
    [TestCase("ResolveVariableValue", false)]
    [TestCase("InvokeFunction", false)]
    public void HandlerExceptionReachesCaller(string stage, bool duringCompilation)
    {
        var c = new ExpressionContext();
        var failure = new InvalidOperationException(stage);
        VariableCollection v = c.Variables;
        Callbacks.BindStock(c, () => 7);
        Callbacks.BindPacks(c);
        switch (stage)
        {
            case nameof(v.ResolveVariableType):
                v.ResolveVariableType += (_, _) => throw failure;
                break;
            case nameof(v.ResolveFunction):
                v.ResolveFunction += (_, _) => throw failure;
                break;
            case nameof(v.ResolveVariableValue):
                v.ResolveVariableValue += (_, _) => throw failure;
                break;
            case nameof(v.InvokeFunction):
                v.InvokeFunction += (_, _) => throw failure;
                break;
        }
        IGenericExpression<int> Compile() => c.CompileGeneric<int>("packs(stock)");
        if (duringCompilation)
        {
            Assert.That(Assert.Throws<InvalidOperationException>(() => Compile()), Is.SameAs(failure));
        }
        else
        {
            IGenericExpression<int> expression = Compile();
            Assert.That(Assert.Throws<InvalidOperationException>(() => expression.Evaluate()), Is.SameAs(failure));
        }
    }
}
