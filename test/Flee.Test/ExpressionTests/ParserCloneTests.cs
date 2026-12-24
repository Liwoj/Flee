using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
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
            var clone = CloneAndDiscardOriginal(out var original);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.That(original.IsAlive, Is.False);
            GC.KeepAlive(clone);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ExpressionContext CloneAndDiscardOriginal(out WeakReference original)
        {
            var context = InvariantContext();
            original = new WeakReference(context);
            return context.Clone();
        }

        [Test]
        public void MutableCultureSettingsAreCopied()
        {
            var original = InvariantContext();
            original.Options.ParseCulture = new CultureInfo("de-DE", false);
            var clone = original.Clone();

            clone.Options.ParseCulture.NumberFormat.CurrencySymbol = "custom";

            Assert.That(original.Options.ParseCulture.NumberFormat.CurrencySymbol, Is.Not.EqualTo("custom"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CultureChangesOnlyAffectTheSelectedContext(bool changeClone)
        {
            var original = InvariantContext();
            var clone = original.Clone();
            var changed = changeClone ? clone : original;
            var unchanged = changeClone ? original : clone;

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
            var parent = InvariantContext().Clone();
            parent.ParserOptions.DecimalSeparator = ',';
            parent.ParserOptions.FunctionArgumentSeparator = ';';
            parent.ParserOptions.RecreateParser();
            var child = parent.Clone();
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
        public void CompiledExpressionContextCanChangeCultureIndependently()
        {
            var original = InvariantContext();
            original.Variables["x"] = 1.0;
            var expression = original.CompileDynamic("x + 1.5");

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
            var original = InvariantContext();
            var engine = new CalculationEngine();
            engine.CreateBatchLoader().Add("warmup", "if(true, 1, 2)", original);
            var context = cloneFirst ? original.Clone() : original;

            context.Options.ParseCulture = new CultureInfo("de-DE", false);
            var loader = engine.CreateBatchLoader();
            loader.Add("amount", "if(true; 1,5; 2,5)", context);
            engine.BatchLoad(loader);

            Assert.That(engine.GetResult("amount"), Is.EqualTo(1.5));
        }

        [Test]
        public void ParseCultureUpdatesForSameLcidCustomizedCulturesAndStaysAtomicOnInvalidSeparators()
        {
            var context = InvariantContext();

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
            var previousCulture = context.Options.ParseCulture;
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
}
