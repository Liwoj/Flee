using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class GuideTests
{
    [Test]
    public void DynamicEvaluationBoxesTheInferredInteger()
    {
        (int first, object? second) = Compilation.Compare();
        Assert.That(first, Is.EqualTo(5));
        Assert.That(second, Is.TypeOf<int>().And.EqualTo(5));
    }

    [Test]
    public void GenericTypeTakesPrecedenceOverConfiguredResultType()
    {
        (object? converted, int generic, object? inferred) = Compilation.Configure();
        Assert.That(converted, Is.TypeOf<double>().And.EqualTo(3d));
        Assert.That(generic, Is.EqualTo(3));
        Assert.That(inferred, Is.True);
    }

    [Test]
    public void CompilationConvertsTheFinalResult()
    {
        Assert.That(Compilation.Divide<int>("units / 2"), Is.EqualTo(3));
        Assert.That(Compilation.Divide<double>("units / 2"), Is.EqualTo(3d));
        Assert.That(Compilation.Divide<double>("units / 2.0"), Is.EqualTo(3.5d));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => Compilation.Divide<int>("units / 2.0"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
    }

    [Test]
    public void InspectRuleBeforeEvaluation()
    {
        (string? text, Type? type, string[]? inputs) = Compilation.Inspect();
        Assert.That(text, Is.EqualTo("quantity * price"));
        Assert.That(type, Is.EqualTo(typeof(decimal)));
        Assert.That(inputs, Is.EquivalentTo(new[] { "quantity", "price" }));
    }

    [Test]
    public void DiscountRuleReadsEachAmount() =>
        Assert.That(Compilation.CheckDiscounts([999m, 1000m, 1200m, 10m]),
            Is.EqualTo(new[] { false, true, true, false }));

    [Test]
    public void CallbacksReadCurrentValues() =>
        Assert.That(Callbacks.Run(), Is.EqualTo((2, 4, 0)));

    [Test]
    public void NamedImportProvidesMethodAndField()
    {
        Assert.That(Imports.Area(3), Is.EqualTo(9 * Math.PI).Within(1e-12));
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Math), "math");
        Assert.That(context.CompileGeneric<double>("math.Sqrt(81)").Evaluate(), Is.EqualTo(9d));
    }
}
