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
    }
}
