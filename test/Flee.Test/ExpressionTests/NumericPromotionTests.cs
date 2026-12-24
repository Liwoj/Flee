using System;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class NumericPromotionTests
    {
        [TestCase((byte)255, (sbyte)-1, 254)]
        [TestCase((short)-1, ushort.MaxValue, 65534)]
        [TestCase('a', (byte)1, 98)]
        [TestCase('a', (sbyte)-1, 96)]
        [TestCase('a', (short)-1, 96)]
        [TestCase('a', ushort.MaxValue, 65632)]
        [TestCase(uint.MaxValue, -1, 4294967294L)]
        [TestCase((short)-1, uint.MaxValue, 4294967294L)]
        [TestCase((byte)1, 4294967295L, 4294967296L)]
        [TestCase(4294967295U, 1UL, 4294967296UL)]
        [TestCase((ushort)2, 4294967295UL, 4294967297UL)]
        [TestCase(0.5d, uint.MaxValue, 4294967295.5d)]
        [TestCase(0.5f, (ushort)65535, 65535.5f)]
        [TestCase(0.5f, 0.25d, 0.75d)]
        public void AdditionPreservesThePromotedTypeInEitherOrder(object left, object right, object expected)
        {
            var context = new ExpressionContext();
            context.Variables["a"] = left;
            context.Variables["b"] = right;

            foreach (var formula in new[] { "a + b", "b + a" })
            {
                var result = context.CompileDynamic(formula).Evaluate();
                Assert.That(result, Is.TypeOf(expected.GetType()), formula);
                Assert.That(result, Is.EqualTo(expected), formula);
            }
        }

        [Test]
        public void CharAndUInt16ArithmeticPromotesConsistentlyToInt32()
        {
            var context = new ExpressionContext();
            context.Variables["ch"] = 'a';
            context.Variables["zero"] = (char)0;
            context.Variables["us"] = ushort.MaxValue;
            context.Variables["one"] = (ushort)1;

            foreach (var isChecked in new[] { false, true })
            {
                context.Options.Checked = isChecked;

                var sum = context.CompileDynamic("ch + us").Evaluate();
                Assert.That(sum, Is.TypeOf<int>());
                Assert.That(sum, Is.EqualTo(65632));
                Assert.That(context.CompileGeneric<bool>("(ch + us) = 65632").Evaluate(), Is.True);

                var diff = context.CompileDynamic("zero - one").Evaluate();
                Assert.That(diff, Is.TypeOf<int>());
                Assert.That(diff, Is.EqualTo(-1));
                Assert.That(context.CompileGeneric<bool>("(zero - one) = -1").Evaluate(), Is.True);
            }
        }

        [TestCase("1UL + -1L")]
        [TestCase("1UL - 1")]
        [TestCase("1L < 1UL")]
        public void MixedOperandsWithoutImplicitPromotionAreRejected(string formula)
        {
            var context = new ExpressionContext();
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        }

        [TestCase("value < 1", false)]
        [TestCase("value <= 1", false)]
        [TestCase("1 >= value", false)]
        [TestCase("value = value", false)]
        [TestCase("value <> value", true)]
        public void NaNIsUnordered(string formula, bool expected)
        {
            var context = new ExpressionContext();
            context.Variables["value"] = double.NaN;
            Assert.That(context.CompileGeneric<bool>(formula).Evaluate(), Is.EqualTo(expected));
        }

        [Test]
        public void InfinityOrdersAboveAndBelowFiniteValues()
        {
            var context = new ExpressionContext();
            context.Variables["value"] = double.PositiveInfinity;
            var expression = context.CompileGeneric<bool>("value > 1");
            Assert.That(expression.Evaluate(), Is.True);
            context.Variables["value"] = double.NegativeInfinity;
            Assert.That(expression.Evaluate(), Is.False);
        }

        [Test]
        public void SignedSmallIntegersDoNotImplicitlyConvertToUInt32()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(UInt32Target));
            context.Variables["sb"] = (sbyte)-1;
            context.Variables["s"] = (short)-1;

            using (Assert.EnterMultipleScope())
            {
                var sbErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("AcceptUInt32(sb)"));
                Assert.That(sbErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

                var sErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("AcceptUInt32(s)"));
                Assert.That(sErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

                context.Options.Checked = true;
                var castSByte = context.CompileGeneric<uint>("cast(sb, uint)");
                Assert.Throws<OverflowException>(() => castSByte.Evaluate());

                var castShort = context.CompileGeneric<uint>("cast(s, uint)");
                Assert.Throws<OverflowException>(() => castShort.Evaluate());

                context.Options.Checked = false;
                Assert.That(context.CompileGeneric<uint>("cast(sb, uint)").Evaluate(), Is.EqualTo(uint.MaxValue));
                Assert.That(context.CompileGeneric<uint>("cast(s, uint)").Evaluate(), Is.EqualTo(uint.MaxValue));
            }
        }
    }

    public static class UInt32Target
    {
        public static uint AcceptUInt32(uint value) => value;
    }
}
