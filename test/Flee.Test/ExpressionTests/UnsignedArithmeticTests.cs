using System;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class UnsignedArithmeticTests
    {
        [TestCase("4294967295U / divisor", (byte)2, 2147483647U)]
        [TestCase("4294967295U % divisor", (ushort)2, 1U)]
        [TestCase("18446744073709551615UL / divisor", (ushort)2, 9223372036854775807UL)]
        [TestCase("18446744073709551615UL % divisor", (byte)2, 1UL)]
        [TestCase("4294967295U / divisor", (short)-2, -2147483647L)]
        public void DivisionAndRemainderUseThePromotedType(string formula, object divisor, object expected)
        {
            var context = new ExpressionContext();
            context.Variables["divisor"] = divisor;

            var result = context.CompileDynamic(formula).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("4294967295U + small", 1U)]
        [TestCase("4294967295U ^ 2", 1U)]
        [TestCase("small - 4294967295U", 3U)]
        [TestCase("4294967295U * small", 4294967294U)]
        [TestCase("small + 18446744073709551615UL", 1UL)]
        [TestCase("18446744073709551615UL * small", 18446744073709551614UL)]
        public void OverflowIsCheckedInThePromotedType(string formula, object wrapped)
        {
            var context = new ExpressionContext();
            context.Variables["small"] = (byte)2;
            context.Options.Checked = true;
            var expression = context.CompileDynamic(formula);
            Assert.Throws<OverflowException>(() => expression.Evaluate());

            context.Options.Checked = false;
            var result = context.CompileDynamic(formula).Evaluate();
            Assert.That(result, Is.TypeOf(wrapped.GetType()));
            Assert.That(result, Is.EqualTo(wrapped));
        }

        [Test]
        public void CheckedAdditionCanCrossTheSignedLimit()
        {
            var context = new ExpressionContext();
            context.Options.Checked = true;
            context.Variables["one"] = (ushort)1;
            Assert.That(context.CompileGeneric<uint>("2147483647U + one").Evaluate(), Is.EqualTo(2147483648U));
        }
    }
}
