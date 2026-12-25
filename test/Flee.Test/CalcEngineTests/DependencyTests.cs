using System;
using System.Collections.Generic;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.CalcEngineTests
{
    [TestFixture]
    public class DependencyTests
    {
        [Test]
        public void RemovingANodeRemovesTransitiveDependentsButKeepsIndependentExpressions()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            engine.Add("price", "10", context);
            engine.Add("quantity", "2", context);
            engine.Add("subtotal", "price * quantity", context);
            engine.Add("total", "subtotal + 1", context);

            Assert.That(engine.GetPrecedents("subtotal"), Is.EquivalentTo(new[] { "price", "quantity" }));
            Assert.That(engine.GetDependents("price"), Is.EqualTo(new[] { "subtotal" }));
            Assert.That(engine.HasPrecedents("total"), Is.True);
            Assert.That(engine.HasDependents("quantity"), Is.True);

            Assert.That(engine.Remove("price"), Is.True);
            Assert.That(engine.Remove("price"), Is.False);
            Assert.That(engine.Contains("subtotal"), Is.False);
            Assert.That(engine.Contains("total"), Is.False);
            Assert.That(engine.Count, Is.EqualTo(1));
            Assert.That(engine.HasDependents("quantity"), Is.False);
            Assert.That(engine.GetResult("quantity"), Is.EqualTo(2));
        }

        [Test]
        public void BatchLoadResolvesForwardReferencesAndRecalculatesSharedDependenciesOnce()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();
            var context = new ExpressionContext();
            context.Variables["input"] = 3;
            loader.Add("total", "leftSide + rightSide", context);
            loader.Add("leftSide", "source * 2", context);
            loader.Add("rightSide", "source + 1", context);
            loader.Add("source", "input", context);
            engine.BatchLoad(loader);
            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(10));

            context.Variables["input"] = 5;
            var recalculated = new List<string>();
            engine.NodeRecalculated += (_, args) => recalculated.Add(args.Name);
            engine.Recalculate("source");

            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(16));
            Assert.That(recalculated, Is.EquivalentTo(new[] { "source", "leftSide", "rightSide", "total" }));
            Assert.That(recalculated[0], Is.EqualTo("source"));
            Assert.That(recalculated[3], Is.EqualTo("total"));
        }

        [Test]
        public void DependencyGraphTracksDirectEdgesAndRemovals()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            engine.Add("price", "5", context);
            engine.Add("subtotal", "price * 2", context);
            engine.Add("total", "subtotal + 1", context);

            var lines = engine.DependencyGraph.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            Assert.That(lines, Does.Contain("price -> subtotal"));
            Assert.That(lines, Does.Contain("subtotal -> total"));
            Assert.That(engine.GetExpression("total").Text, Is.EqualTo("subtotal + 1"));

            engine.Remove("subtotal");
            Assert.That(engine.DependencyGraph, Does.Contain("price"));
            Assert.That(engine.DependencyGraph, Does.Not.Contain("subtotal"));
            Assert.That(engine.DependencyGraph, Does.Not.Contain("total"));
        }

        [Test]
        public void CircularBatchCanBeReplacedByAValidBatch()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();
            var context = new ExpressionContext();
            loader.Add("first", "second + 1", context);
            loader.Add("second", "first + 1", context);

            Assert.Throws<CircularReferenceException>(() => engine.BatchLoad(loader));
            Assert.That(engine.Count, Is.Zero);

            var replacement = engine.CreateBatchLoader();
            replacement.Add("first", "second + 1", context);
            replacement.Add("second", "10", context);
            engine.BatchLoad(replacement);
            Assert.That(engine.GetResult<int>("first"), Is.EqualTo(11));
        }

        [Test]
        public void FailedBatchReportsTheOffendingExpressionAndClearsPartialResults()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();
            var context = new ExpressionContext();
            loader.Add("amount", "10", context);
            loader.Add("invalid", "amount AND true", context);

            var error = Assert.Throws<BatchLoadCompileException>(() => engine.BatchLoad(loader));

            Assert.That(error!.AtomName, Is.EqualTo("invalid"));
            Assert.That(error.ExpressionText, Is.EqualTo("amount AND true"));
            Assert.That(error.InnerException, Is.TypeOf<ExpressionCompileException>());
            Assert.That(engine.Count, Is.Zero);
            Assert.That(engine.Contains("amount"), Is.False);
        }

        [Test]
        public void RejectsDuplicateNamesAndInvalidResultRequests()
        {
            var engine = new CalculationEngine();
            engine.Add("value", "42", new ExpressionContext());

            Assert.Throws<ArgumentException>(() => engine.Add("VALUE", "0", new ExpressionContext()));
            Assert.Throws<ArgumentException>(() => engine.GetResult<double>("value"));
            Assert.Throws<ArgumentException>(() => engine.GetResult("missing"));
            Assert.That(engine.GetResult<int>("value"), Is.EqualTo(42));
        }

        [Test]
        public void AddRestoresContextAfterSuccessfulCompilation()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            context.Variables["x"] = 1;

            engine.Add("a", "x + 1", context);

            Assert.That(context.CalculationEngine, Is.Null);
            Assert.That(context.CompileGeneric<int>("9").Evaluate(), Is.EqualTo(9));
            Assert.That(engine.GetResult<int>("a"), Is.EqualTo(2));

            context.Variables["x"] = 10;
            engine.Recalculate("a");
            Assert.That(engine.GetResult<int>("a"), Is.EqualTo(11));

            Assert.That(engine.Remove("a"), Is.True);
            Assert.That(context.CompileGeneric<int>("2").Evaluate(), Is.EqualTo(2));
        }

        [Test]
        public void AddSupportsNoCloneContextFromSimpleCalcEngine()
        {
            var simple = new SimpleCalcEngine();
            simple.AddDynamic("entry", "42");
            var context = simple["entry"].Context;

            var engine = new CalculationEngine();
            var priceContext = new ExpressionContext();
            priceContext.Variables["p"] = 5;
            engine.Add("price", "p", priceContext);
            engine.Add("total", "price + 1", context);

            Assert.That(context.CalculationEngine, Is.Null);
            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(6));

            priceContext.Variables["p"] = 10;
            engine.Recalculate("price");
            Assert.That(engine.GetResult<int>("total"), Is.EqualTo(11));
        }

        private sealed class ThrowingCloneCultureInfo : System.Globalization.CultureInfo
        {
            public ThrowingCloneCultureInfo() : base("en-US") { }

            public override object Clone() => throw new InvalidOperationException("Clone failed");
        }

        [Test]
        public void AddRemovesTemporaryNodeWhenContextCloningFails()
        {
            var engine = new CalculationEngine();
            var failingContext = new ExpressionContext();
            failingContext.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            failingContext.Options.ParseCulture = new ThrowingCloneCultureInfo();

            Assert.Throws<InvalidOperationException>(() => engine.Add("a", "1", failingContext));
            Assert.That(engine.Contains("a"), Is.False);
            Assert.That(engine.Count, Is.Zero);

            engine.Add("a", "42", new ExpressionContext());
            Assert.That(engine.GetResult<int>("a"), Is.EqualTo(42));
        }

        [Test]
        public void RecalculateDeduplicatesRootsAndStillDetectsCycles()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            context.Variables["x"] = 1;
            engine.Add("a", "x", context);
            engine.Add("b", "a + 1", new ExpressionContext());

            var recalculated = new List<string>();
            engine.NodeRecalculated += (_, args) => recalculated.Add(args.Name);

            context.Variables["x"] = 5;
            engine.Recalculate("a", "A", "a");

            Assert.That(engine.GetResult<int>("b"), Is.EqualTo(6));
            Assert.That(recalculated, Is.EqualTo(new[] { "a", "b" }));

            engine.Add("cycle", "cycle + 1", new ExpressionContext());
            Assert.Throws<CircularReferenceException>(() => engine.Recalculate("a", "a", "cycle"));
        }

        [Test]
        public void BatchLoadHandlesImportedStaticMembersUndefinedNamesAndReuse()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();
            var context = new ExpressionContext();
            context.Imports.AddType(typeof(Math));
            loader.Add("doubled", "circle + 1", context);
            loader.Add("circle", "PI * 2", context);

            engine.BatchLoad(loader);
            Assert.That(engine.GetResult<double>("doubled"), Is.EqualTo(Math.PI * 2 + 1));

            // Reusing the same BatchLoader must preserve forward-reference dependency edges.
            var secondEngine = new CalculationEngine();
            secondEngine.BatchLoad(loader);
            Assert.That(secondEngine.GetResult<double>("doubled"), Is.EqualTo(Math.PI * 2 + 1));

            // Undefined identifiers should fail with BatchLoadCompileException, not KeyNotFoundException.
            var badLoader = engine.CreateBatchLoader();
            badLoader.Add("broken", "missingIdentifier + 1", new ExpressionContext());
            var compileError = Assert.Throws<BatchLoadCompileException>(() => engine.BatchLoad(badLoader));
            Assert.That(compileError?.AtomName, Is.EqualTo("broken"));
            Assert.That(compileError?.Message, Is.EqualTo("Batch Load: The expression for atom 'broken' could not be compiled"));
            Assert.That(compileError?.InnerException, Is.TypeOf<ExpressionCompileException>());
            Assert.That(engine.Count, Is.Zero);
        }

        [Test]
        public void BatchLoadPreservesExistingStateOnCycleAndClearsOnRuntimeFailure()
        {
            var engine = new CalculationEngine();
            engine.Add("existing", "42", new ExpressionContext());

            var circularLoader = engine.CreateBatchLoader();
            circularLoader.Add("a", "b + 1", new ExpressionContext());
            circularLoader.Add("b", "a + 1", new ExpressionContext());
            Assert.Throws<CircularReferenceException>(() => engine.BatchLoad(circularLoader));
            Assert.That(engine.GetResult<int>("existing"), Is.EqualTo(42));

            var runtimeFailLoader = engine.CreateBatchLoader();
            runtimeFailLoader.Add("x", "1", new ExpressionContext());
            runtimeFailLoader.Add("y", "x / 0", new ExpressionContext());
            Assert.Throws<DivideByZeroException>(() => engine.BatchLoad(runtimeFailLoader));
            Assert.That(engine.Count, Is.Zero);
        }

        [Test]
        public void BatchLoaderRejectsDuplicateNamesAndAllowsRetryAfterParseFailure()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();
            var context = new ExpressionContext();

            // Failed parse in BatchLoader.Add must not reserve the atom name
            Assert.Catch<Exception>(() => loader.Add("item", "1 +", context));
            loader.Add("item", "10", context);

            // Case-insensitive duplicate atom names must be rejected
            Assert.Throws<ArgumentException>(() => loader.Add("ITEM", "20", context));

            engine.BatchLoad(loader);
            Assert.That(engine.GetResult<int>("item"), Is.EqualTo(10));
        }

        [Test]
        public void RemovingASelfReferencingNodeDoesNotOverflowStack()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            engine.Add("a", "a + 1", context);

            Assert.Throws<CircularReferenceException>(() => engine.Recalculate("a"));
            Assert.That(engine.Remove("a"), Is.True);
            Assert.That(engine.Contains("a"), Is.False);
            Assert.That(engine.Count, Is.Zero);
        }

        [Test]
        public void RemovingRootOfLayeredDiamondDagAvoidsExponentialTraversal()
        {
            var engine = new CalculationEngine();
            engine.Add("n0", "1", new ExpressionContext());

            for (int i = 1; i <= 30; i++)
            {
                engine.Add($"a{i}", $"n{i - 1} + 1", new ExpressionContext());
                engine.Add($"b{i}", $"n{i - 1} + 2", new ExpressionContext());
                engine.Add($"n{i}", $"a{i} + b{i}", new ExpressionContext());
            }

            Assert.That(engine.Count, Is.EqualTo(91));
            Assert.That(engine.Remove("n0"), Is.True);
            Assert.That(engine.Count, Is.Zero);
        }

        [Test]
        public void DeepAcyclicChainRecalculatesAndRemovesWithoutStackOverflow()
        {
            var engine = new CalculationEngine();
            var rootContext = new ExpressionContext();
            rootContext.Variables["seed"] = 1;
            engine.Add("n0", "seed", rootContext);

            const int depth = 2400;
            for (int i = 1; i <= depth; i++)
            {
                engine.Add($"n{i}", $"n{i - 1} + 1", new ExpressionContext());
            }

            rootContext.Variables["seed"] = 10;

            Exception? threadFailure = null;
            var thread = new System.Threading.Thread(() =>
            {
                try
                {
                    engine.Recalculate("n0");
                    Assert.That(engine.GetResult<int>($"n{depth}"), Is.EqualTo(10 + depth));
                    Assert.That(engine.Remove("n0"), Is.True);
                    Assert.That(engine.Count, Is.Zero);
                }
                catch (Exception ex)
                {
                    threadFailure = ex;
                }
            }, maxStackSize: 256 * 1024);

            thread.Start();
            thread.Join();

            if (threadFailure != null)
            {
                throw threadFailure;
            }
        }

        [Test]
        public void BatchLoadDoesNotReportFalseCyclesForOwnerMembersRootImportsOrDynamicVariables()
        {
            var engine = new CalculationEngine();
            var loader = engine.CreateBatchLoader();

            var ownerCtx = new ExpressionContext(new BatchShadowOwner { x = 10, b = 5 });
            var mathCtx = new ExpressionContext();
            mathCtx.Imports.AddType(typeof(Math));

            Type dynType = typeof(int);
            object dynValue = 20;
            var dynCtx = new ExpressionContext();
            dynCtx.Variables.ResolveVariableType += (_, args) =>
            {
                if (string.Equals(args.VariableName, "dyn", StringComparison.OrdinalIgnoreCase))
                {
                    args.VariableType = dynType;
                }
            };
            dynCtx.Variables.ResolveVariableValue += (_, args) =>
            {
                if (string.Equals(args.VariableName, "dyn", StringComparison.OrdinalIgnoreCase))
                {
                    args.VariableValue = dynValue;
                }
            };

            loader.Add("x", "x + 1", ownerCtx);
            loader.Add("PI", "PI * 2", mathCtx);
            loader.Add("dyn", "dyn + 1", dynCtx);
            loader.Add("a", "b + 1", ownerCtx);
            loader.Add("b", "a + 1", new ExpressionContext());

            engine.BatchLoad(loader);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(engine.GetResult<int>("x"), Is.EqualTo(11));
                Assert.That(engine.GetResult<double>("PI"), Is.EqualTo(Math.PI * 2));
                Assert.That(engine.GetResult<int>("dyn"), Is.EqualTo(21));
                Assert.That(engine.GetResult<int>("a"), Is.EqualTo(6));
                Assert.That(engine.GetResult<int>("b"), Is.EqualTo(7));
            }

            // Reusing BatchLoader after changing dynamic variable type picks up the new type cleanly.
            dynType = typeof(double);
            dynValue = 2.5;
            engine.BatchLoad(loader);
            Assert.That(engine.GetResult<double>("dyn"), Is.EqualTo(3.5));

            // Inaccessible private owner members do not mask a real cycle.
            var cycleLoader = engine.CreateBatchLoader();
            cycleLoader.Add("secret", "secret + 1", ownerCtx);
            Assert.Throws<CircularReferenceException>(() => engine.BatchLoad(cycleLoader));
        }

        [Test]
        public void NonIntSelfReferencingAtomThrowsCircularReferenceExceptionAndRollsBack()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;

            using (Assert.EnterMultipleScope())
            {
                Assert.Throws<CircularReferenceException>(() => engine.Add("a", "a + 1.5", context));
                Assert.That(engine.Contains("a"), Is.False);

                Assert.Throws<CircularReferenceException>(() => engine.Add("b", "b + 1L", context));
                Assert.That(engine.Contains("b"), Is.False);

                Assert.Throws<CircularReferenceException>(() => engine.Add("s", "s + \"x\"", context));
                Assert.That(engine.Contains("s"), Is.False);

                Assert.That(engine.Count, Is.Zero);
            }

            // Engine remains usable after rolled-back self-references.
            engine.Add("a", "2.5", context);
            Assert.That(engine.GetResult<double>("a"), Is.EqualTo(2.5));
        }

        [Test]
        public void BatchLoadDiscoversDependenciesInComplexInTarget()
        {
            var engine = new CalculationEngine();
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Variables["rows"] = new[] { new[] { 1, 2 }, new[] { 3, 4 } };

            var loader = engine.CreateBatchLoader();
            loader.Add("found", "1 in if(flag, matrix, matrix)[idx]", context);
            loader.Add("flag", "true", context);
            loader.Add("idx", "0", context);
            loader.Add("matrix", "rows", context);
            loader.Add("unused", "99", context);

            engine.BatchLoad(loader);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(engine.GetPrecedents("found"), Is.EquivalentTo(new[] { "flag", "matrix", "idx" }));
                Assert.That(engine.GetResult<bool>("found"), Is.True);
            }
        }

        public sealed class BatchShadowOwner
        {
            public int x { get; set; }
            public int b { get; set; }
            private int secret => 1;
        }
    }
}
