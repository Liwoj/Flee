using System;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class CastTests
    {
        // Representative conversions from ValidCasts.txt.
        [TestCase("cast(100, int)", 100)]
        [TestCase("cast(100, long)", 100L)]
        [TestCase("cast(255U, byte)", byte.MaxValue)]
        [TestCase("cast(-128, sbyte)", sbyte.MinValue)]
        [TestCase("cast(32767, short)", short.MaxValue)]
        [TestCase("cast(65535U, ushort)", ushort.MaxValue)]
        [TestCase("cast(2147483647U, int)", int.MaxValue)]
        [TestCase("cast(4294967295L, uint)", uint.MaxValue)]
        [TestCase("cast(9223372036854775807UL, long)", long.MaxValue)]
        [TestCase("cast(123L, ulong)", 123UL)]
        [TestCase("cast(-3.9, int)", -3)]
        [TestCase("cast(1.25, single)", 1.25f)]
        [TestCase("cast('^', double)", 94d)]
        [TestCase("cast(100.75M, int)", 100)]
        [TestCase("cast(cast(42, object), int)", 42)]
        [TestCase("cast(cast(\"text\", object), string)", "text")]
        public void CheckedConversionPreservesTheDestinationType(string formula, object expected)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.Checked = true;

            var result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void ImportedEnumConvertsToAndFromUnderlyingType()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(DayOfWeek), "days");

            var day = context.CompileDynamic("cast(5, days.DayOfWeek)").Evaluate();
            Assert.That(day, Is.TypeOf<DayOfWeek>());
            Assert.That(day, Is.EqualTo(DayOfWeek.Friday));
            context.Variables["day"] = day;
            var number = context.CompileDynamic("cast(day, int)").Evaluate();
            Assert.That(number, Is.TypeOf<int>());
            Assert.That(number, Is.EqualTo(5));
        }

        [Test]
        public void BoxedEnumRoundTripsThroughObject()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(DayOfWeek));
            context.Variables["day"] = DayOfWeek.Friday;
            var expression = context.CompileDynamic("cast(cast(day, object), DayOfWeek)");

            Assert.That(expression.Evaluate(), Is.EqualTo(DayOfWeek.Friday));
        }

        [TestCase(typeof(IComparable), "string")]
        [TestCase(typeof(IComparable), "ICloneable")]
        [TestCase(typeof(ICloneable), "IComparable")]
        public void ExplicitInterfaceCastsPreserveTheInstance(Type source, string destination)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(IComparable));
            context.Imports.AddType(typeof(ICloneable));
            context.Variables.DefineVariable("text", source);
            var text = new string('a', 5);
            context.Variables["text"] = text;

            var result = context.CompileDynamic($"cast(text, {destination})").Evaluate();
            Assert.That(result, Is.SameAs(text));
        }

        [Test]
        public void ReferenceArrayCastRejectsValueTypeElements()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["items"] = new[] { 1, 2 };
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("cast(items, object[])"));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.InvalidExplicitCast));
        }

        [Test]
        public void ArrayDowncastChecksRuntimeTypeOnEveryEvaluation()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables.DefineVariable("items", typeof(object[]));
            var expression = context.CompileDynamic("cast(items, string[])");
            var strings = new[] { "a" };
            context.Variables["items"] = strings;
            Assert.That(expression.Evaluate(), Is.SameAs(strings));

            context.Variables["items"] = new object[] { "a" };
            Assert.Throws<InvalidCastException>(() => expression.Evaluate());
        }
    }
}
