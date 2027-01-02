using System;
using System.Globalization;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ExpressionContractTests
{
    public class Owner
    {
        public int Value { get; set; }

        [ExpressionOwnerMemberAccess(true)]
        private int Allowed() => Value + 1;

        [ExpressionOwnerMemberAccess(false)]
        public int Denied => Value;
    }

    public struct Period
    {
        public DateTime Start;
    }

    [Test]
    public void ChainedFieldAccessUsesTheCurrentValueTypeOwner()
    {
        var context = new ExpressionContext(new Period { Start = new DateTime(2026, 1, 1) });
        IGenericExpression<int> expression = context.CompileGeneric<int>("Start.Year");
        Assert.That(expression.Evaluate(), Is.EqualTo(2026));

        expression.Owner = new Period { Start = new DateTime(2027, 1, 1) };
        Assert.That(expression.Evaluate(), Is.EqualTo(2027));
    }

    [Test]
    public void ReplacingTheCloneOwnerDoesNotChangeTheOriginal([Values] bool emitToAssembly)
    {
        var owner = new Owner { Value = 4 };
        var context = new ExpressionContext(owner);
        context.Options.EmitToAssembly = emitToAssembly;
        IGenericExpression<int> original = context.CompileGeneric<int>("Value * 2");
        Assert.Throws<ArgumentException>(() => original.Owner = new object());
        var clone = (IGenericExpression<int>)original.Clone();
        clone.Owner = new Owner { Value = 7 };

        Assert.That(clone.Evaluate(), Is.EqualTo(14));
        Assert.That(original.Owner, Is.SameAs(owner));
        Assert.That(original.Evaluate(), Is.EqualTo(8));
        Assert.Throws<ArgumentException>(() => clone.Owner = new object());
        Assert.Throws<ArgumentNullException>(() => clone.Owner = null!);
        Assert.That(clone.Evaluate(), Is.EqualTo(14));
    }

    [Test]
    public void MemberAccessAttributeOverridesOwnerVisibility()
    {
        var context = new ExpressionContext(new Owner { Value = 2 });
        Assert.That(context.CompileDynamic("Allowed()").Evaluate(), Is.EqualTo(3));

        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Denied"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void ResettingResultTypeRestoresDynamicInference()
    {
        var context = new ExpressionContext();
        context.Options.ResultType = typeof(double);
        IDynamicExpression first = context.CompileDynamic("2 + 3");

        context.Options.ResultType = null;
        context.Options.ResultType = null;
        Assert.That(context.Options.ResultType, Is.Null);
        IDynamicExpression second = context.CompileDynamic("true");

        Assert.That(second.Info.ResultType, Is.EqualTo(typeof(bool)));
        Assert.That(second.Evaluate(), Is.True);
        Assert.That(first.Info.ResultType, Is.EqualTo(typeof(double)));
        Assert.That(first.Evaluate(), Is.TypeOf<double>().And.EqualTo(5d));
    }

    [Test]
    public void ResettingTheCompiledContextPreservesTheOriginalExpression()
    {
        IDynamicExpression first = new ExpressionContext().CompileDynamic("2 + 3");
        Assert.That(first.Context.Options.ResultType, Is.EqualTo(typeof(int)));

        first.Context.Options.ResultType = null;
        IDynamicExpression second = first.Context.CompileDynamic("true");

        Assert.That(second.Info.ResultType, Is.EqualTo(typeof(bool)));
        Assert.That(first.Info.ResultType, Is.EqualTo(typeof(int)));
        Assert.That(first.Evaluate(), Is.TypeOf<int>().And.EqualTo(5));
    }

    [Test]
    public void ResettingAClonePreservesTheSourceTarget()
    {
        var source = new ExpressionContext();
        source.Options.ResultType = typeof(double);
        ExpressionContext clone = source.Clone();

        clone.Options.ResultType = null;

        Assert.That(clone.CompileDynamic("1").Info.ResultType, Is.EqualTo(typeof(int)));
        Assert.That(source.Options.ResultType, Is.EqualTo(typeof(double)));
        Assert.That(source.CompileDynamic("1").Info.ResultType, Is.EqualTo(typeof(double)));
    }

    [Test]
    public void ResultTypeAppliesAfterDivisionWhileIntegersAsDoublesChangesTheOperands()
    {
        var context = new ExpressionContext();
        context.Options.ResultType = typeof(double);
        object result = context.CompileDynamic("5 / 2").Evaluate();
        Assert.That(result, Is.TypeOf<double>());
        Assert.That(result, Is.EqualTo(2d));
        Assert.That(context.CompileGeneric<double>("5 / 2").Evaluate(), Is.EqualTo(2d));

        context.Options.IntegersAsDoubles = true;
        Assert.That(context.CompileGeneric<double>("5 / 2").Evaluate(), Is.EqualTo(2.5d));
    }

    [Test]
    public void GenericAndDynamicResultRequirementsRejectIncompatibleExpressions()
    {
        var context = new ExpressionContext();
        ExpressionCompileException? generic = Assert.Throws<ExpressionCompileException>(() => context.CompileGeneric<bool>("1"));
        Assert.That(generic!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

        context.Options.ResultType = typeof(bool);
        ExpressionCompileException? dynamicError = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("1"));
        Assert.That(dynamicError!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        Assert.That(context.CompileGeneric<int>("1").Evaluate(), Is.EqualTo(1));
        Assert.That(context.CompileDynamic("1 = 1").Evaluate(), Is.True);
    }

    [Test]
    public void CloneRetainsSourceTextAndOnlyReferencesTopLevelNames()
    {
        const string text = "word.Length + offset + offset";
        var context = new ExpressionContext();
        context.Variables["word"] = "abc";
        context.Variables["offset"] = 1;
        IExpression clone = context.CompileDynamic(text).Clone();

        Assert.That(clone.Text, Is.EqualTo(text));
        Assert.That(clone.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "word", "offset" }));
    }

    [TestCase("flag.HasValue and flag.Value", false)]
    [TestCase("not flag.HasValue or flag.Value", true)]
    [TestCase("if(flag.HasValue, flag.Value, true)", true)]
    public void NullableGuardsShortCircuitAndReadUpdatedValues(string formula, bool whenMissing)
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables.DefineVariable("flag", typeof(bool?));
        IGenericExpression<bool> expression = context.CompileGeneric<bool>(formula);

        Assert.That(expression.Evaluate(), Is.EqualTo(whenMissing));
        context.Variables["flag"] = true;
        Assert.That(expression.Evaluate(), Is.True);
        context.Variables["flag"] = false;
        Assert.That(expression.Evaluate(), Is.False);
    }
}
