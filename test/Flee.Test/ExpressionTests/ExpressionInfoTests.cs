using System;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ExpressionInfoTests
{
    [Test]
    public void ResultTypeReflectsFinalConversionBeforeDynamicBoxing()
    {
        var context = new ExpressionContext();
        Assert.That(context.CompileDynamic("2 + 3").Info.ResultType, Is.EqualTo(typeof(int)));

        context.Options.ResultType = typeof(double);
        Assert.That(context.CompileDynamic("2 + 3").Info.ResultType, Is.EqualTo(typeof(double)));
        Assert.That(context.CompileGeneric<int>("2 + 3").Info.ResultType, Is.EqualTo(typeof(int)));

        context.Options.ResultType = typeof(object);
        Assert.That(context.CompileDynamic("2 + 3").Info.ResultType, Is.EqualTo(typeof(object)));
    }

    [Test]
    public void ReadingResultTypeAfterOptionChangesAndCloningDoesNotResolveValues()
    {
        var context = new ExpressionContext();
        context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
        int calls = 0;
        context.Variables.ResolveVariableValue += (_, e) =>
        {
            calls++;
            e.VariableValue = 42;
        };
        IDynamicExpression expression = context.CompileDynamic("x");
        expression.Context.Options.ResultType = typeof(string);
        var clone = (IDynamicExpression)expression.Clone();
        expression.Context.Options.ResultType = typeof(double);
        clone.Context.Options.ResultType = typeof(object);

        Assert.That(expression.Info.ResultType, Is.EqualTo(typeof(int)));
        Assert.That(clone.Info.ResultType, Is.EqualTo(typeof(int)));
        Assert.That(calls, Is.Zero);
        Assert.That(clone.Evaluate(), Is.EqualTo(42));
        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void ResultTypePreservesDeclaredBaseAndNullableTypes()
    {
        var context = new ExpressionContext();
        context.Variables.DefineVariable("error", typeof(Exception));
        context.Variables["error"] = new ArgumentException();
        IDynamicExpression error = context.CompileDynamic("error");
        Assert.That(error.Evaluate(), Is.TypeOf<ArgumentException>());
        Assert.That(error.Info.ResultType, Is.EqualTo(typeof(Exception)));

        context.Variables.DefineVariable("number", typeof(int?));
        IDynamicExpression number = context.CompileDynamic("number");
        Assert.That(number.Evaluate(), Is.Null);
        Assert.That(number.Info.ResultType, Is.EqualTo(typeof(int?)));
        context.Variables["number"] = 42;
        Assert.That(number.Evaluate(), Is.EqualTo(42));
        Assert.That(number.Info.ResultType, Is.EqualTo(typeof(int?)));
    }

    [Test]
    public void OnlyUntypedNullHasNoResultType()
    {
        var context = new ExpressionContext();
        Assert.That(context.CompileDynamic("null").Info.ResultType, Is.Null);
        context.Options.ResultType = typeof(object);
        IDynamicExpression typed = context.CompileDynamic("null");
        Assert.That(typed.Info.ResultType, Is.EqualTo(typeof(object)));
        Assert.That(typed.Evaluate(), Is.Null);
        Assert.That(context.CompileGeneric<string>("null").Info.ResultType, Is.EqualTo(typeof(string)));
    }

    [Test]
    public void SimpleEngineExposesCompiledTypesForDependencies()
    {
        var engine = new SimpleCalcEngine();
        engine.AddGeneric<double>("subtotal", "42");
        engine.AddDynamic("total", "subtotal + 1");
        Assert.That(engine["subtotal"].Info.ResultType, Is.EqualTo(typeof(double)));
        Assert.That(engine["total"].Info.ResultType, Is.EqualTo(typeof(double)));
    }

    [Test]
    public void CaseSensitiveReferencesKeepDistinctNamesAndDeduplicateRepeatedUses()
    {
        var context = new ExpressionContext();
        context.Options.CaseSensitive = true;
        context.Variables["x"] = 2;
        context.Variables["X"] = 3;
        IDynamicExpression expression = context.CompileDynamic("x + X + x");

        Assert.That(expression.Evaluate(), Is.EqualTo(7));
        Assert.That(expression.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "x", "X" }));
    }

    [Test]
    public void DefaultReferencesDeduplicateCaseVariants()
    {
        var context = new ExpressionContext();
        context.Variables["x"] = 2;
        IGenericExpression<int> expression = context.CompileGeneric<int>("x + X + x");

        Assert.That(expression.Evaluate(), Is.EqualTo(6));
        Assert.That(expression.Info.GetReferencedVariables(), Has.Length.EqualTo(1));
    }
}
