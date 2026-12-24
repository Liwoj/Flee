using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class NumericPromotionTests
    {
        [TestCase((byte)255, (sbyte)-1, 254)]
        [TestCase((short)-1, ushort.MaxValue, 65534)]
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
    }
}
