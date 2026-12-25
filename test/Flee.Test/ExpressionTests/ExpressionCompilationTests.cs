using System.Globalization;
using System.Linq;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ExpressionCompilationTests
    {
        // Debug builds also validate the emitted IL length on the executing runtime.
        [Test]
        public void CompilesStraightLineArithmetic()
        {
            var expression = new ExpressionContext().CompileGeneric<int>("1 + 2");

            Assert.That(expression.Evaluate(), Is.EqualTo(3));
        }

        [Test, SetCulture("cs-CZ")]
        public void InvariantArgumentSeparatorIsNotParsedAsADecimalComma()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            var expression = context.CompileGeneric<string>("\"TEST\".Substring(0,2)");

            Assert.That(expression.Evaluate(), Is.EqualTo("TE"));
        }

        [Test]
        public void ConcatenationCombinesStringsAndBoxedValues()
        {
            var context = new ExpressionContext();
            context.Variables["name"] = "item";
            context.Variables["number"] = 42;
            var label = context.CompileDynamic("name + \" #\" + number");

            Assert.That(label.Evaluate(), Is.EqualTo("item #42"));
        }

        [Test]
        public void DurationLiteralPreservesDaysAndTime()
        {
            var result = new ExpressionContext().CompileDynamic("##1.02:03:04#").Evaluate();
            Assert.That(result, Is.EqualTo(new System.TimeSpan(1, 2, 3, 4)));
        }

        [Test, SetCulture("cs-CZ")]
        [TestCase("##23:45#", "23:45:00")]
        [TestCase("##23:00:00#", "23:00:00")]
        [TestCase("##1.23:45#", "1.23:45:00")]
        [TestCase("##1.01:00:00#", "1.01:00:00")]
        [TestCase("##12.23:45:11#", "12.23:45:11")]
        [TestCase("##129.23:45:11.44#", "129.23:45:11.4400000")]
        [TestCase("##129.23:45:11.1234567#", "129.23:45:11.1234567")]
        public void DurationLiteralUsesInvariantConstantFormat(string formula, string expectedConstant)
        {
            var expected = System.TimeSpan.ParseExact(expectedConstant, "c", CultureInfo.InvariantCulture);
            var actual = new ExpressionContext().CompileGeneric<System.TimeSpan>(formula).Evaluate();

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void DateTimeLiteralPreservesDateTimeKind()
        {
            var context = new ExpressionContext();
            context.ParserOptions.DateTimeFormat = "yyyy-MM-ddTHH:mm:ssK";

            var expected = System.DateTime.ParseExact(
                "2026-01-01T12:00:00Z",
                context.ParserOptions.DateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None);
            var actual = context.CompileGeneric<System.DateTime>("#2026-01-01T12:00:00Z#").Evaluate();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(actual, Is.EqualTo(expected));
                Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
                Assert.That(actual.Kind, Is.Not.EqualTo(System.DateTimeKind.Unspecified));
            }
        }

        [Test]
        public void CompilesBothPathsAcrossALongBranch([Values(false, true)] bool emitToAssembly)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.EmitToAssembly = emitToAssembly;
            context.Variables["skip"] = true;
            context.Variables["amount"] = 2;
            var sum = string.Join(" + ", Enumerable.Repeat("amount", 40));
            var expression = context.CompileGeneric<int>($"if(skip, {sum}, {sum}) + if(skip, 7, {sum})");

            Assert.That(expression.Evaluate(), Is.EqualTo(87));
            context.Variables["skip"] = false;
            Assert.That(expression.Evaluate(), Is.EqualTo(160));
        }
    }
}
