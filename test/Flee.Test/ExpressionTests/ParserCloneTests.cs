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
    }
}
