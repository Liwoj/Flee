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

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.Variables.ContainsKey("amount"), Is.False);
                Assert.That(original.Variables["AMOUNT"], Is.EqualTo(42));
            }
        }

        [Test]
        public void ClonesKeepExistingImportsAndIsolateNewOnes()
        {
            var original = new ExpressionContext();
            original.Imports.AddType(typeof(Math), "Numbers");
            var clone = original.Clone();

            clone.Imports.AddType(typeof(Convert), "Numbers");
            original.Imports.AddType(typeof(string), "Text");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(clone.CompileDynamic("Numbers.Abs(-2)").Evaluate(), Is.EqualTo(2));
                Assert.That(clone.CompileDynamic("Numbers.ToInt32(true)").Evaluate(), Is.EqualTo(1));
                Assert.Throws<ExpressionCompileException>(() => original.CompileDynamic("Numbers.ToInt32(true)"));
                Assert.Throws<ExpressionCompileException>(() => clone.CompileDynamic("Text.IsNullOrEmpty(\"\")"));
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void LiveExpressionReleasesDiscardedClones(bool cloneTemplate, bool importType)
        {
            var context = new ExpressionContext();
            if (importType)
            {
                context.Imports.AddType(typeof(Math), "Math");
            }
            var original = (cloneTemplate ? context.Clone() : context).CompileDynamic("1 + 2");
            var variables = DiscardClones(original);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.That(Array.FindAll(variables, reference => reference.IsAlive), Is.Empty);
            GC.KeepAlive(original);
        }

        [Test]
        public void ClonePreservesVariableAndFunctionHandlersIndependently()
        {
            var context = new ExpressionContext();
            context.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 42;
            context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
            context.Variables.InvokeFunction += (_, e) => e.Result = 10;

            var clonedContext = context.Clone();
            Assert.That(clonedContext.CompileGeneric<int>("x + fn()").Evaluate(), Is.EqualTo(52));

            var original = context.CompileGeneric<int>("x + fn()");
            var clone = (IGenericExpression<int>)original.Clone();
            Assert.That(clone.Evaluate(), Is.EqualTo(52));

            clone.Context.Variables.ResolveVariableValue += (_, e) => e.VariableValue = 100;
            clone.Context.Variables.InvokeFunction += (_, e) => e.Result = 20;

            Assert.That(clone.Evaluate(), Is.EqualTo(120));
            Assert.That(original.Evaluate(), Is.EqualTo(52));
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
