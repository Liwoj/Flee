using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CollectionTests
    {
        [Test]
        public void NestedIndexersReadCurrentDictionaryAndArrayValues()
        {
            var context = new ExpressionContext();
            var positions = new Dictionary<string, int> { ["prior"] = 0, ["current"] = 1 };
            context.Variables["positions"] = positions;
            context.Variables["amounts"] = new[] { 10.0, 25.5 };
            var delta = context.CompileDynamic("amounts[positions[\"current\"]] - amounts[positions[\"prior\"]]");

            Assert.That(delta.Evaluate(), Is.EqualTo(15.5));
            positions["current"] = 0;
            Assert.That(delta.Evaluate(), Is.Zero);
        }

        [TestCase("dates[0].Year", 2026)]
        [TestCase("names[1].Length", 3)]
        [TestCase("numbers[0]", 42)]
        [TestCase("names[0][1]", 'b')]
        public void IndexersSupportValueAndReferenceTypeMembers(string formula, object expected)
        {
            var context = new ExpressionContext();
            context.Variables["dates"] = new[] { new DateTime(2026, 1, 1) };
            context.Variables["names"] = new[] { "ab", "xyz" };
            context.Variables["numbers"] = new List<int> { 42 };

            var result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("items[true]")]
        [TestCase("items[1, 2]")]
        [TestCase("\"text\" in items")]
        [TestCase("1 in number")]
        public void IncompatibleCollectionOperationsFailAtCompilation(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["items"] = new[] { 1, 2 };
            context.Variables["number"] = 1;

            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [Test]
        public void ArrayBoundsAreCheckedAtEvaluation()
        {
            var context = new ExpressionContext();
            context.Variables["values"] = new[] { 10 };
            context.Variables["index"] = 1;
            var expression = context.CompileDynamic("values[index]");

            Assert.Throws<IndexOutOfRangeException>(() => expression.Evaluate());
            context.Variables["index"] = 0;
            Assert.That(expression.Evaluate(), Is.EqualTo(10));
        }

        [Test]
        public void InSearchesListElementsAndDictionaryKeys()
        {
            var context = new ExpressionContext();
            context.Variables["numbers"] = new List<int> { 2, 3 };
            context.Variables["map"] = new Dictionary<int, int> { [2] = 3 };
            context.Variables["key"] = 2;
            var inList = context.CompileGeneric<bool>("key in numbers");
            var inMap = context.CompileGeneric<bool>("key in map");

            Assert.That(inList.Evaluate(), Is.True);
            Assert.That(inMap.Evaluate(), Is.True);
            context.Variables["key"] = 3;
            Assert.That(inList.Evaluate(), Is.True);
            Assert.That(inMap.Evaluate(), Is.False);
        }
    }
}
