using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ParserCloneTests
{
    private static ExpressionContext InvariantContext()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        return context;
    }

    [Test]
    public void CloneDoesNotKeepTheOriginalParserOwnerAlive()
    {
        ExpressionContext clone = CloneAndDiscardOriginal(out WeakReference? original);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(original.IsAlive, Is.False);
        GC.KeepAlive(clone);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ExpressionContext CloneAndDiscardOriginal(out WeakReference original)
    {
        ExpressionContext context = InvariantContext();
        original = new WeakReference(context);
        return context.Clone();
    }

    [Test]
    public void MutableCultureSettingsAreCopied()
    {
        ExpressionContext original = InvariantContext();
        original.Options.ParseCulture = new CultureInfo("de-DE", false);
        ExpressionContext clone = original.Clone();

        clone.Options.ParseCulture.NumberFormat.CurrencySymbol = "custom";

        Assert.That(original.Options.ParseCulture.NumberFormat.CurrencySymbol, Is.Not.EqualTo("custom"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void CultureChangesOnlyAffectTheSelectedContext(bool changeClone)
    {
        ExpressionContext original = InvariantContext();
        ExpressionContext clone = original.Clone();
        ExpressionContext changed = changeClone ? clone : original;
        ExpressionContext unchanged = changeClone ? original : clone;

        changed.Options.ParseCulture = new CultureInfo("de-DE", false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unchanged.CompileDynamic("if(true, 1.5, 2.5)").Evaluate(), Is.EqualTo(1.5));
            Assert.That(changed.CompileDynamic("if(true; 1,5; 2,5)").Evaluate(), Is.EqualTo(1.5));
            Assert.That(unchanged.CompileDynamic("#12/31/2024#").Evaluate(), Is.EqualTo(new DateTime(2024, 12, 31)));
            Assert.That(changed.CompileDynamic("#31.12.2024#").Evaluate(), Is.EqualTo(new DateTime(2024, 12, 31)));
        }
    }

    [Test]
    public void RebuildingANestedClonesParserPreservesCustomSeparatorsOnItsParent()
    {
        ExpressionContext parent = InvariantContext().Clone();
        parent.ParserOptions.DecimalSeparator = ',';
        parent.ParserOptions.FunctionArgumentSeparator = ';';
        parent.ParserOptions.RecreateParser();
        ExpressionContext child = parent.Clone();
        const string localized = "if(true; 1,25M; 2,5M)";
        Assert.That(child.CompileDynamic(localized).Evaluate(), Is.EqualTo(1.25m));

        child.ParserOptions.DecimalSeparator = '.';
        child.ParserOptions.FunctionArgumentSeparator = ',';
        child.ParserOptions.RecreateParser();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(parent.CompileDynamic(localized).Evaluate(), Is.EqualTo(1.25m));
            Assert.That(child.CompileDynamic("if(true, 1.25M, 2.5M)").Evaluate(), Is.EqualTo(1.25m));
        }
    }

    [Test]
    public void CustomDecimalSeparatorIsIsolatedAcrossClonesAndCompiledExpressions()
    {
        ExpressionContext parent = InvariantContext();
        parent.ParserOptions.DecimalSeparator = ':';
        parent.ParserOptions.RecreateParser();
        ExpressionContext child = parent.Clone();
        ExpressionContext nested = child.Clone();
        IDynamicExpression expression = child.CompileDynamic("1:5");

        parent.ParserOptions.DecimalSeparator = '.';
        parent.ParserOptions.RecreateParser();
        child.ParserOptions.FunctionArgumentSeparator = ';';
        child.ParserOptions.DecimalSeparator = ',';
        child.ParserOptions.RecreateParser();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(parent.CompileGeneric<double>("1.5").Evaluate(), Is.EqualTo(1.5));
            Assert.That(child.CompileGeneric<float>("1,5f").Evaluate(), Is.EqualTo(1.5f));
            Assert.That(nested.CompileGeneric<decimal>("1:5m").Evaluate(), Is.EqualTo(1.5m));
            Assert.That(expression.Context.CompileDynamic("1:5").Evaluate(), Is.EqualTo(1.5));
            Assert.That(expression.Evaluate(), Is.EqualTo(1.5));
        }
    }

    [Test]
    public void CompiledExpressionContextCanChangeCultureIndependently()
    {
        ExpressionContext original = InvariantContext();
        original.Variables["x"] = 1.0;
        IDynamicExpression expression = original.CompileDynamic("x + 1.5");

        expression.Context.Options.ParseCulture = new CultureInfo("de-DE", false);
        original.Variables["x"] = 2.0;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(expression.Evaluate(), Is.EqualTo(3.5));
            Assert.That(expression.Context.CompileDynamic("x + 1,5").Evaluate(), Is.EqualTo(3.5));
            Assert.That(original.CompileDynamic("x + 1.5").Evaluate(), Is.EqualTo(3.5));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void BatchLoaderUsesTheCurrentSeparatorsAfterTheIdentifierParserWasUsed(bool cloneFirst)
    {
        ExpressionContext original = InvariantContext();
        var engine = new CalculationEngine();
        engine.CreateBatchLoader().Add("warmup", "if(true, 1, 2)", original);
        ExpressionContext context = cloneFirst ? original.Clone() : original;

        context.Options.ParseCulture = new CultureInfo("de-DE", false);
        BatchLoader loader = engine.CreateBatchLoader();
        loader.Add("amount", "if(true; 1,5; 2,5)", context);
        engine.BatchLoad(loader);

        Assert.That(engine.GetResult("amount"), Is.EqualTo(1.5));
    }

    [Test]
    public void ParseCultureUpdatesForSameLcidCustomizedCulturesAndStaysAtomicOnInvalidSeparators()
    {
        ExpressionContext context = InvariantContext();

        var custom = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        custom.NumberFormat.NumberDecimalSeparator = ",";
        custom.TextInfo.ListSeparator = ";";
        custom.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";

        // Same LCID (127) as InvariantCulture, but different separators/date pattern.
        context.Options.ParseCulture = custom;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Options.ParseCulture, Is.SameAs(custom));
            Assert.That(context.CompileDynamic("if(true; 1,5; 2,5)").Evaluate(), Is.EqualTo(1.5));
            Assert.That(context.CompileDynamic("#2026-03-15#").Evaluate(), Is.EqualTo(new DateTime(2026, 3, 15)));
        }

        // Re-assigning InvariantCulture resets ParserOptions even after manual overrides.
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.ParserOptions.DecimalSeparator = ',';
        context.ParserOptions.FunctionArgumentSeparator = ';';
        // Without calling RecreateParser(), assigning a matching culture still rebuilds the stale tokenizer.
        context.Options.ParseCulture = custom;
        Assert.That(context.CompileDynamic("if(true; 1,5; 2,5)").Evaluate(), Is.EqualTo(1.5));

        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        CultureInfo previousCulture = context.Options.ParseCulture;
        Assert.That(context.CompileDynamic("if(true, 1.5, 2.5)").Evaluate(), Is.EqualTo(1.5));

        // Invalid multi-character or empty separator throws without leaving ParseCulture or ParserOptions half-updated.
        var invalidMulti = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        invalidMulti.NumberFormat.NumberDecimalSeparator = ",";
        invalidMulti.TextInfo.ListSeparator = ";;";

        var invalidEmpty = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        invalidEmpty.NumberFormat.NumberDecimalSeparator = ",";
        invalidEmpty.TextInfo.ListSeparator = "";

        Assert.Throws<FormatException>(() => context.Options.ParseCulture = invalidMulti);
        Assert.Throws<FormatException>(() => context.Options.ParseCulture = invalidEmpty);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Options.ParseCulture, Is.SameAs(previousCulture));
            Assert.That(context.ParserOptions.DecimalSeparator, Is.EqualTo('.'));
            Assert.That(context.ParserOptions.FunctionArgumentSeparator, Is.EqualTo(','));
            Assert.That(context.CompileDynamic("if(true, 1.5, 2.5)").Evaluate(), Is.EqualTo(1.5));
        }
    }
}
