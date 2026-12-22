using System;
using System.Runtime.CompilerServices;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CloneTests
    {
        [Test]
        public void ChangingCaseSensitivityOnlyResetsTheClonesVariables()
        {
            var original = new ExpressionContext();
            original.Variables["amount"] = 42;
            var clone = original.Clone();

            clone.Options.CaseSensitive = true;

            Assert.That(clone.Variables.ContainsKey("amount"), Is.False);
            Assert.That(original.Variables["AMOUNT"], Is.EqualTo(42));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LiveExpressionReleasesDiscardedClones(bool cloneTemplate)
        {
            var context = new ExpressionContext();
            var original = (cloneTemplate ? context.Clone() : context).CompileDynamic("1 + 2");
            var variables = DiscardClones(original);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.That(Array.FindAll(variables, reference => reference.IsAlive), Is.Empty);
            GC.KeepAlive(original);
        }

        // End the lifetime of stack references to discarded expressions before collecting.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference[] DiscardClones(IDynamicExpression original)
        {
            var references = new WeakReference[10];
            for (int i = 0; i < references.Length; i++)
            {
                var clone = original.Clone();
                references[i] = new WeakReference(clone.Context.Variables);
            }
            return references;
        }
    }
}
