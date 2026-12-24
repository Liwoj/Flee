using System;
using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class NumericTests
    {
        [TestCase("456 XOR 100", 428)]
        [TestCase("4294967295U XOR 4294967295U", 0U)]
        [TestCase("100L XOR 200L", 172L)]
        [TestCase("1 << 33", 2)]
        [TestCase("-8L >> 1", -4L)]
        [TestCase("1UL << 65", 2UL)]
        [TestCase("4294967295U >> 1", 2147483647U)]
        [TestCase("18446744073709551615UL >> 63", 1UL)]
        [TestCase("4294967295U / 2U", 2147483647U)]
        [TestCase("4294967295U % 2U", 1U)]
        [TestCase("42L ^ 0", 1L)]
        [TestCase("42L ^ 1", 42L)]
        public void IntegerOperationsPreserveWidthAndSign(string formula, object expected)
        {
            var result = new ExpressionContext().CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        // Boundary cases from CheckedTests.txt with the exact unchecked CLR result.
        [TestCase("2147483647 + 1", int.MinValue)]
        [TestCase("(-2147483647 - 1) - 1", int.MaxValue)]
        [TestCase("50000 * 50000", -1794967296)]
        [TestCase("4294967295U + 1U", 0U)]
        [TestCase("0U - 1U", uint.MaxValue)]
        [TestCase("65536U * 65536U", 0U)]
        [TestCase("9223372036854775807L + 1L", long.MinValue)]
        [TestCase("18446744073709551615UL + 1UL", 0UL)]
        [TestCase("cast(128, sbyte)", sbyte.MinValue)]
        [TestCase("cast(256, byte)", (byte)0)]
        [TestCase("cast(32768, short)", short.MinValue)]
        [TestCase("cast(-1, ushort)", ushort.MaxValue)]
        [TestCase("cast(4294967295U, int)", -1)]
        [TestCase("cast(-1, uint)", uint.MaxValue)]
        [TestCase("cast(18446744073709551615UL, long)", -1L)]
        [TestCase("cast(-1L, ulong)", ulong.MaxValue)]
        public void OverflowDependsOnCheckedOption(string formula, object wrappedValue)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.Checked = false;
            var result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(wrappedValue.GetType()));
            Assert.That(result, Is.EqualTo(wrappedValue));

            context.Options.Checked = true;
            var expression = context.CompileDynamic(formula);
            Assert.Throws<OverflowException>(() => expression.Evaluate());
        }

        [TestCase("cast(128U, sbyte)")]
        [TestCase("cast(256U, byte)")]
        [TestCase("cast(32768U, short)")]
        [TestCase("cast(65536U, ushort)")]
        [TestCase("cast(2147483648L, int)")]
        [TestCase("cast(4294967296UL, uint)")]
        [TestCase("cast(9.0E+19, long)")]
        [TestCase("cast(-1.25, ulong)")]
        public void CheckedCastRejectsOutOfRangeValuesAtEvaluation(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.Checked = true;
            var expression = context.CompileDynamic(formula);

            Assert.Throws<OverflowException>(() => expression.Evaluate());
        }

        [TestCase("1 / 0")]
        [TestCase("1 % 0")]
        [TestCase("1.0M / 0.0M")]
        public void DivisionByZeroFailsAtEvaluation(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            var expression = context.CompileDynamic(formula);

            Assert.Throws<DivideByZeroException>(() => expression.Evaluate());
        }

        [Test]
        public void DecimalModePreservesLiteralPrecisionDuringSubtractionAndComparison()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Options.RealLiteralDataType = RealLiteralDataType.Decimal;
            var difference = context.CompileDynamic("1.0000000000000001 - 1.0").Evaluate();
            Assert.That(difference, Is.TypeOf<decimal>());
            Assert.That(difference, Is.EqualTo(0.0000000000000001m));

            context.Variables["amount"] = 9.9999999999999999m;
            var atLimit = context.CompileGeneric<bool>("amount >= 10.0");
            Assert.That(atLimit.Evaluate(), Is.False);
            context.Variables["amount"] = 10m;
            Assert.That(atLimit.Evaluate(), Is.True);
        }
    }
}
