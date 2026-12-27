using System;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ComparisonTests
{
    [TestCase(StringComparison.Ordinal, false)]
    [TestCase(StringComparison.OrdinalIgnoreCase, true)]
    public void StringEqualityAndInequalityUseTheConfiguredComparison(StringComparison comparison, bool equal)
    {
        var context = new ExpressionContext();
        context.Options.StringComparison = comparison;
        context.Variables["name"] = "ABC";

        Assert.That(context.CompileGeneric<bool>("name = \"abc\"").Evaluate(), Is.EqualTo(equal));
        Assert.That(context.CompileGeneric<bool>("name <> \"abc\"").Evaluate(), Is.EqualTo(!equal));
    }

    [Test]
    public void EnumValuesCanBeComparedOnlyWithTheSameEnumType()
    {
        var context = new ExpressionContext();
        context.Variables["today"] = DayOfWeek.Monday;
        context.Variables["other"] = DayOfWeek.Tuesday;
        context.Variables["kind"] = DateTimeKind.Utc;

        Assert.That(context.CompileGeneric<bool>("today <> other").Evaluate(), Is.True);
        Assert.That(context.CompileGeneric<bool>("today < other").Evaluate(), Is.True);
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("today = kind"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
    }

    [Test]
    public void ReferenceEqualityReadsTheCurrentInstances()
    {
        var context = new ExpressionContext();
        object first = new object();
        context.Variables["a"] = first;
        context.Variables["b"] = new object();
        IGenericExpression<bool> equal = context.CompileGeneric<bool>("a = b");

        Assert.That(equal.Evaluate(), Is.False);
        context.Variables["b"] = first;
        Assert.That(equal.Evaluate(), Is.True);
    }
}
