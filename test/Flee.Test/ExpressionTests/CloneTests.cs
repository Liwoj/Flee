using System;
using System.Runtime.CompilerServices;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CloneTests
    {
        [Test]
        public void CloneSharesExpressionVariablesUntilReassigned(
            [Values] bool cloneContext, [Values] bool dynamicSubtotal, [Values] bool dynamicTotal)
        {
            IExpression CompileSubtotal(ExpressionContext context) => dynamicSubtotal
                ? context.CompileDynamic("units * 12")
                : context.CompileGeneric<int>("units * 12");

            IExpression CompileTotal(ExpressionContext context) => dynamicTotal
                ? context.CompileDynamic("subtotal + 5")
                : context.CompileGeneric<int>("subtotal + 5");

            int Evaluate(IExpression total) => dynamicTotal
                ? (int)((IDynamicExpression)total).Evaluate()
                : ((IGenericExpression<int>)total).Evaluate();

            var context = new ExpressionContext();
            context.Variables["units"] = 2;
            var subtotal = CompileSubtotal(context);
            context.Variables["subtotal"] = subtotal;
            var original = CompileTotal(context);
            var clone = cloneContext ? CompileTotal(context.Clone()) : original.Clone();

            clone.Context.Variables["units"] = 3;
            Assert.That(clone.Context.Variables["subtotal"], Is.SameAs(subtotal));
            Assert.That(Evaluate(clone), Is.EqualTo(29));

            context.Variables["units"] = 4;
            Assert.That(Evaluate(clone), Is.EqualTo(53));

            clone.Context.Variables["subtotal"] = CompileSubtotal(clone.Context);
            Assert.That(Evaluate(clone), Is.EqualTo(41));
            Assert.That(Evaluate(original), Is.EqualTo(53));
        }

        [Test]
        public void CloneSharesStoredObjectsButIsolatesAssignments([Values] bool cloneContext)
        {
            var context = new ExpressionContext();
            var items = new[] { 1 };
            context.Variables["items"] = items;
            context.Variables["units"] = 2;
            var original = context.CompileGeneric<int>("items[0] + units");
            var clone = cloneContext
                ? context.Clone().CompileGeneric<int>(original.Text)
                : (IGenericExpression<int>)original.Clone();

            items[0] = 10;
            clone.Context.Variables["units"] = 3;
            Assert.That(clone.Evaluate(), Is.EqualTo(13));
            Assert.That(original.Evaluate(), Is.EqualTo(12));

            clone.Context.Variables["items"] = new[] { 20 };
            Assert.That(clone.Evaluate(), Is.EqualTo(23));
            Assert.That(original.Evaluate(), Is.EqualTo(12));
        }

        [Test]
        public void ClonedSimpleCalcEngineExpressionReadsCurrentDependencyInputs()
        {
            var engine = new SimpleCalcEngine();
            engine.Context.Variables["units"] = 2;
            engine.AddGeneric<int>("subtotal", "units * 12");
            engine.AddDynamic("total", "subtotal + 5");
            var clone = (IDynamicExpression)engine["total"].Clone();

            Assert.That(clone.Evaluate(), Is.EqualTo(29));
            engine["subtotal"].Context.Variables["units"] = 4;
            Assert.That(clone.Evaluate(), Is.EqualTo(53));
        }

        [Test]
        public void ClonedCalculationEngineExpressionReadsUpdatedResultsAfterRecalculation()
        {
            var context = new ExpressionContext();
            context.Variables["units"] = 2;
            var engine = new CalculationEngine();
            engine.Add("subtotal", "units * 12", context);
            engine.Add("total", "subtotal + 5", context);
            var clone = (IDynamicExpression)engine.GetExpression("total").Clone();

            context.Variables["units"] = 4;
            Assert.That(clone.Evaluate(), Is.EqualTo(29));
            engine.Recalculate("subtotal");
            Assert.That(clone.Evaluate(), Is.EqualTo(53));
        }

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

        [Test]
        public void CompilingFromCalculationEngineOrClonedContextDoesNotCorruptEngineOrOptions()
        {
            var engine = new CalculationEngine();
            engine.Add("entry", "42", new ExpressionContext());
            engine.Add("dependent", "entry + 1", new ExpressionContext());

            var entryExpr = engine.GetExpression("entry");
            var dependentExpr = engine.GetExpression("dependent");

            // Cloning a dependent engine expression still evaluates against the engine.
            var dependentClone = (IDynamicExpression)dependentExpr.Clone();
            Assert.That(dependentClone.Evaluate(), Is.EqualTo(43));

            // Compiling from the expression's context, its clone, or a cloned expression's context
            // must not overwrite the engine atom or mutate the original expression's options.
            var fromOriginalContext = entryExpr.Context.CompileGeneric<string>("\"other\"");
            var fromClonedContext = entryExpr.Context.Clone().CompileDynamic("1");
            var fromClonedExprContext = entryExpr.Clone().Context.CompileDynamic("2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(fromOriginalContext.Evaluate(), Is.EqualTo("other"));
                Assert.That(fromClonedContext.Evaluate(), Is.EqualTo(1));
                Assert.That(fromClonedExprContext.Evaluate(), Is.EqualTo(2));
                Assert.That(engine.GetResult<int>("entry"), Is.EqualTo(42));
                Assert.That(engine.GetResult<int>("dependent"), Is.EqualTo(43));
                Assert.That(entryExpr.Context.Options.ResultType, Is.EqualTo(typeof(int)));
                Assert.That(entryExpr.Context.Clone().CalculationEngine, Is.Null);
            }

            // SimpleCalcEngine expressions also reset NoClone after compilation.
            var simpleEngine = new SimpleCalcEngine();
            simpleEngine.AddGeneric<int>("a", "10");
            var simpleExpr = simpleEngine["a"];
            var compiledFromSimple = simpleExpr.Context.CompileGeneric<string>("\"text\"");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(compiledFromSimple.Evaluate(), Is.EqualTo("text"));
                Assert.That(simpleExpr.Context.Options.ResultType, Is.EqualTo(typeof(int)));
            }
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
