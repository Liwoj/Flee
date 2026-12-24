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
    }
}
