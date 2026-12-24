using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class VariableCollectionTests
    {
        [Test]
        public void DuplicateNamePreservesTheDeclaredTypeAndValue()
        {
            var variables = new ExpressionContext().Variables;
            variables.DefineVariable("amount", typeof(int));
            variables["amount"] = 7;

            Assert.Throws<ArgumentException>(() => variables.Add("AMOUNT", "seven"));
            Assert.That(variables.GetVariableType("amount"), Is.EqualTo(typeof(int)));
            Assert.That(variables["amount"], Is.EqualTo(7));
            Assert.That(variables.Remove("amount"), Is.True);
            Assert.Throws<ArgumentException>(() => variables.GetVariableType("amount"));
        }

        [Test]
        public void EnumerationAndCopyExposeCurrentNameValuePairs()
        {
            var variables = new ExpressionContext().Variables;
            ICollection<KeyValuePair<string, object>> pairs = variables;
            pairs.Add(new KeyValuePair<string, object>("price", 1));
            variables["price"] = 2;
            variables["label"] = "item";
            var expected = new[]
            {
                new KeyValuePair<string, object>("price", 2),
                new KeyValuePair<string, object>("label", "item")
            };

            Assert.That(variables.Keys, Is.EquivalentTo(new[] { "price", "label" }));
            Assert.That(variables.Values, Is.EquivalentTo(new object[] { 2, "item" }));
            Assert.That(variables, Is.EquivalentTo(expected));
            var copy = new KeyValuePair<string, object>[variables.Count + 1];
            pairs.CopyTo(copy, 1);
            Assert.That(copy[0], Is.EqualTo(default(KeyValuePair<string, object>)));
            Assert.That(new ArraySegment<KeyValuePair<string, object>>(copy, 1, 2), Is.EquivalentTo(expected));
        }

        [Test]
        public void ResolverMustReturnTheDeclaredType()
        {
            var context = new ExpressionContext();
            context.Variables.ResolveVariableType += (_, args) => args.VariableType = typeof(double);
            var expression = context.CompileDynamic("amount + 1");
            expression.Context.Variables.ResolveVariableValue += (_, args) => args.VariableValue = "10";

            Assert.Throws<ArgumentException>(() => expression.Evaluate());
        }

        [Test]
        public void CloneCanReplaceItsResolverWithoutChangingTheOriginal()
        {
            var context = new ExpressionContext();
            context.Variables.ResolveVariableType += (_, args) => args.VariableType = typeof(decimal);
            var original = context.CompileDynamic("amount");
            var clone = (IDynamicExpression)original.Clone();
            original.Context.Variables.ResolveVariableValue += (_, args) => args.VariableValue = 1m;
            EventHandler<ResolveVariableValueEventArgs> first = (_, args) => args.VariableValue = 2m;
            clone.Context.Variables.ResolveVariableValue += first;
            Assert.That(clone.Evaluate(), Is.EqualTo(2m));

            clone.Context.Variables.ResolveVariableValue -= first;
            clone.Context.Variables.ResolveVariableValue += (_, args) => args.VariableValue = 9.9999999999999999m;
            Assert.That(clone.Evaluate(), Is.EqualTo(9.9999999999999999m));
            Assert.That(original.Evaluate(), Is.EqualTo(1m));
        }

        [TestCase("if(true, amount, missing)")]
        [TestCase("if(false, missing, amount)")]
        public void ConditionalOnlyResolvesTheSelectedValue(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.ResolveVariableType += (_, args) => args.VariableType = typeof(int);
            context.Variables.ResolveVariableValue += (_, args) =>
            {
                if (args.VariableName == "missing")
                    throw new InvalidOperationException();
                args.VariableValue = 42;
            };

            Assert.That(context.CompileDynamic(formula).Evaluate(), Is.EqualTo(42));
        }

        [Test]
        public void PairOperationsRequireBothTheNameAndTheCurrentValue()
        {
            var variables = new ExpressionContext().Variables;
            variables["amount"] = 123;
            ICollection<KeyValuePair<string, object>> pairs = variables;
            var stale = new KeyValuePair<string, object>("amount", 999);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pairs.Contains(stale), Is.False);
                Assert.That(pairs.Remove(stale), Is.False);
                Assert.That(variables.ContainsKey("amount"), Is.True);
            }

            var matching = new KeyValuePair<string, object>("AMOUNT", 123);
            Assert.That(pairs.Contains(matching), Is.True);
            Assert.That(pairs.Remove(matching), Is.True);
            Assert.That(variables.ContainsKey("amount"), Is.False);
            Assert.That(pairs.Remove(matching), Is.False);
        }

        [Test]
        public void PairOperationsRespectCaseSensitiveNames()
        {
            var context = new ExpressionContext();
            context.Options.CaseSensitive = true;
            context.Variables["amount"] = 123;
            ICollection<KeyValuePair<string, object>> pairs = context.Variables;
            var differentCase = new KeyValuePair<string, object>("AMOUNT", 123);
            var exact = new KeyValuePair<string, object>("amount", 123);

            Assert.That(pairs.Contains(differentCase), Is.False);
            Assert.That(pairs.Remove(differentCase), Is.False);
            Assert.That(pairs.Contains(exact), Is.True);
            Assert.That(pairs.Remove(exact), Is.True);
        }

        [Test]
        public void PairOperationsRejectNullNames()
        {
            ICollection<KeyValuePair<string, object>> pairs = new ExpressionContext().Variables;
            var pair = new KeyValuePair<string, object>(null!, 123);

            Assert.Throws<ArgumentNullException>(() => pairs.Contains(pair));
            Assert.Throws<ArgumentNullException>(() => pairs.Remove(pair));
        }

        [Test]
        public void PairWithNullValueDistinguishesDeclaredAndMissingVariables()
        {
            var variables = new ExpressionContext().Variables;
            variables.DefineVariable("text", typeof(string));
            ICollection<KeyValuePair<string, object>> pairs = variables;
            var pair = new KeyValuePair<string, object>("text", null!);

            Assert.That(pairs.Contains(pair), Is.True);
            Assert.That(pairs.Remove(pair), Is.True);
            Assert.That(pairs.Contains(pair), Is.False);
        }

        [Test]
        public void IndexerRejectsIncompatibleValueForDefinedVariable()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("available", typeof(int));
            context.Variables["available"] = 7;
            var canShip = context.CompileGeneric<bool>("available > 0");

            Assert.Throws<ArgumentException>(() => context.Variables["available"] = 7m);
            Assert.That(context.Variables.GetVariableType("available"), Is.EqualTo(typeof(int)));
            Assert.That(context.Variables["available"], Is.EqualTo(7));
            Assert.That(canShip.Evaluate(), Is.True);
        }

        [Test]
        public void IndexerRejectsIncompatibleValueForImplicitlyDefinedVariable()
        {
            var context = new ExpressionContext();
            context.Variables["available"] = 7;
            var canShip = context.CompileGeneric<bool>("available > 0");

            Assert.Throws<ArgumentException>(() => context.Variables["available"] = 7m);
            Assert.That(context.Variables.GetVariableType("available"), Is.EqualTo(typeof(int)));
            Assert.That(context.Variables["available"], Is.EqualTo(7));
            Assert.That(canShip.Evaluate(), Is.True);
        }

        [Test]
        public void DefinedValueTypeVariableDefaultsToDefaultValue()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("available", typeof(int));
            var expr = context.CompileGeneric<int>("available + 1");

            Assert.That(context.Variables["available"], Is.EqualTo(0));
            Assert.That(expr.Evaluate(), Is.EqualTo(1));
        }

        [Test]
        public void IndexerAllowsNullSubtypeAndNullableAssignments()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("count", typeof(int));
            context.Variables["count"] = 5;
            context.Variables["count"] = null!;
            Assert.That(context.Variables["count"], Is.EqualTo(0));

            context.Variables.DefineVariable("flag", typeof(bool?));
            context.Variables["flag"] = true;
            Assert.That(context.Variables["flag"], Is.EqualTo(true));
            context.Variables["flag"] = null!;
            Assert.That(context.Variables["flag"], Is.Null);
            Assert.Throws<ArgumentException>(() => context.Variables["flag"] = 1);
            Assert.That(context.Variables["flag"], Is.Null);

            context.Variables.DefineVariable("comparable", typeof(IComparable));
            context.Variables["comparable"] = 42;
            Assert.That(context.Variables["comparable"], Is.EqualTo(42));
            context.Variables["comparable"] = "ok";
            Assert.That(context.Variables["comparable"], Is.EqualTo("ok"));
            Assert.Throws<ArgumentException>(() => context.Variables["comparable"] = new object());
            Assert.That(context.Variables["comparable"], Is.EqualTo("ok"));
        }

        [Test]
        public void ExpressionVariablesRejectIncompatibleReassignment()
        {
            var innerContext = new ExpressionContext();
            innerContext.Options.ParseCulture = CultureInfo.InvariantCulture;
            IDynamicExpression dynamicInt1 = innerContext.CompileDynamic("1 + 2");
            IDynamicExpression dynamicInt2 = innerContext.CompileDynamic("4 + 5");
            IDynamicExpression dynamicDouble = innerContext.CompileDynamic("1.5 + 2.5");

            var context = new ExpressionContext();
            context.Variables["dyn"] = dynamicInt1;
            var dynOuter = context.CompileGeneric<int>("dyn + 1");
            Assert.That(dynOuter.Evaluate(), Is.EqualTo(4));

            context.Variables["dyn"] = dynamicInt2;
            Assert.That(dynOuter.Evaluate(), Is.EqualTo(10));

            Assert.Throws<ArgumentException>(() => context.Variables["dyn"] = dynamicDouble);
            Assert.Throws<ArgumentException>(() => context.Variables["dyn"] = 42);
            Assert.Throws<ArgumentNullException>(() => context.Variables["dyn"] = null!);
            Assert.That(context.Variables["dyn"], Is.SameAs(dynamicInt2));
            Assert.That(dynOuter.Evaluate(), Is.EqualTo(10));

            IGenericExpression<int> genericInt1 = innerContext.CompileGeneric<int>("1 + 2");
            IGenericExpression<int> genericInt2 = innerContext.CompileGeneric<int>("4 + 5");
            IGenericExpression<double> genericDouble = innerContext.CompileGeneric<double>("1.5 + 2.5");

            context.Variables["gen"] = genericInt1;
            var genOuter = context.CompileGeneric<int>("gen + 1");
            Assert.That(genOuter.Evaluate(), Is.EqualTo(4));

            context.Variables["gen"] = genericInt2;
            Assert.That(genOuter.Evaluate(), Is.EqualTo(10));

            Assert.Throws<ArgumentException>(() => context.Variables["gen"] = genericDouble);
            Assert.Throws<ArgumentException>(() => context.Variables["gen"] = 42);
            Assert.Throws<ArgumentNullException>(() => context.Variables["gen"] = null!);
            Assert.That(context.Variables["gen"], Is.SameAs(genericInt2));
            Assert.That(genOuter.Evaluate(), Is.EqualTo(10));
        }

        [Test]
        public void DynamicExpressionVariableUsesCompiledResultTypeAndPreservesDeclaredType()
        {
            var innerContext = new ExpressionContext();
            innerContext.Options.ResultType = typeof(object);
            IDynamicExpression objectExpr = innerContext.CompileDynamic("1 + 2");

            var stringContext = new ExpressionContext();
            IDynamicExpression stringExpr = stringContext.CompileDynamic("\"ok\"");

            var context = new ExpressionContext();
            context.Variables["dyn"] = objectExpr;
            var outer = context.CompileDynamic("dyn");
            Assert.That(context.Variables.GetVariableType("dyn"), Is.EqualTo(typeof(object)));
            Assert.That(outer.Evaluate(), Is.EqualTo(3));

            context.Variables["dyn"] = stringExpr;
            Assert.That(context.Variables.GetVariableType("dyn"), Is.EqualTo(typeof(object)));
            Assert.That(outer.Evaluate(), Is.EqualTo("ok"));

            // Mutating Options.ResultType after compilation must not bypass type validation.
            var intContext = new ExpressionContext();
            IDynamicExpression intExpr = intContext.CompileDynamic("1");
            context.Variables["num"] = intExpr;
            var numOuter = context.CompileDynamic("num + 1");

            IDynamicExpression badExpr = stringContext.CompileDynamic("\"bad\"");
            badExpr.Context.Options.ResultType = typeof(int);

            Assert.Throws<ArgumentException>(() => context.Variables["num"] = badExpr);
            Assert.That(numOuter.Evaluate(), Is.EqualTo(2));

            var untypedExpr = new UntypedDynamicExpression(new ExpressionContext());
            Assert.Throws<ArgumentException>(() => context.Variables["num"] = untypedExpr);
            Assert.That(numOuter.Evaluate(), Is.EqualTo(2));
        }

        [Test]
        public void ReplacedVariableWithIncompatibleTypeThrowsInsteadOfReturningDefault()
        {
            var context = new ExpressionContext();
            bool resolverCalled = false;
            context.Variables.ResolveVariableValue += (_, args) =>
            {
                resolverCalled = true;
                args.VariableValue = 99;
            };

            context.Variables["x"] = 42;
            var expr = context.CompileGeneric<int>("x + 1");
            Assert.That(expr.Evaluate(), Is.EqualTo(43));

            context.Variables.Remove("x");
            context.Variables["x"] = "hello";
            Assert.Throws<ArgumentException>(() => expr.Evaluate());
            Assert.That(resolverCalled, Is.False);

            context.Variables.Remove("x");
            context.Variables.DefineVariable("x", typeof(string));
            Assert.Throws<ArgumentException>(() => expr.Evaluate());
            Assert.That(resolverCalled, Is.False);
        }

        [Test]
        public void ReplacedVariableWithAssignableSubtypeEvaluatesValue()
        {
            var context = new ExpressionContext();
            context.Variables.DefineVariable("x", typeof(object));
            var expr = context.CompileGeneric<object>("x");

            context.Variables.Remove("x");
            context.Variables["x"] = "hello";
            Assert.That(expr.Evaluate(), Is.EqualTo("hello"));

            context.Variables.Remove("x");
            context.Variables["x"] = 42;
            Assert.That(expr.Evaluate(), Is.EqualTo(42));

            context.Variables.Remove("x");
            var inner = new ExpressionContext().CompileGeneric<string>("\"from-expr\"");
            context.Variables["x"] = inner;
            Assert.That(expr.Evaluate(), Is.EqualTo("from-expr"));
        }

        [Test]
        public void FailedAddRollsBackVariableRegistration()
        {
            var context = new ExpressionContext();
            var exprContext = new ExpressionContext();
            exprContext.Options.ResultType = typeof(int);
            var badExpr = new NonDynamicCustomExpression(exprContext);

            Assert.Throws<ArgumentException>(() => context.Variables.Add("broken", badExpr));
            Assert.That(context.Variables.ContainsKey("broken"), Is.False);
            Assert.That(context.Variables.Count, Is.Zero);

            // Key remains usable for a subsequent valid registration.
            context.Variables.Add("broken", 42);
            Assert.That(context.Variables["broken"], Is.EqualTo(42));
        }

        private sealed class NonDynamicCustomExpression : IExpression
        {
            public NonDynamicCustomExpression(ExpressionContext context) => Context = context;
            public IExpression Clone() => this;
            public ExpressionContext Context { get; }
            public ExpressionInfo Info => null!;
            public object Owner { get; set; } = null!;
            public string Text => string.Empty;
        }

        private sealed class UntypedDynamicExpression : IDynamicExpression
        {
            public UntypedDynamicExpression(ExpressionContext context) => Context = context;
            public object Evaluate() => 0;
            public IExpression Clone() => this;
            public ExpressionContext Context { get; }
            public ExpressionInfo Info => null!;
            public object Owner { get; set; } = null!;
            public string Text => string.Empty;
        }
    }
}
