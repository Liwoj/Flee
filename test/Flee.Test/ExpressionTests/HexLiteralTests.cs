using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class HexLiteralTests
    {
        [TestCase("-0x2147483648", -142929835592L)]
        [TestCase("-0x2147483648L", -142929835592L)]
        [TestCase("-0x2147483647", -142929835591L)]
        [TestCase("-2147483648", int.MinValue)]
        [TestCase("-9223372036854775808", long.MinValue)]
        [TestCase("-9223372036854775808L", long.MinValue)]
        public void DecimalMinimaAreSpecialOnlyInDecimalNotation(string formula, object expected)
        {
            var result = new ExpressionContext().CompileDynamic(formula).Evaluate();
            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("-0x9223372036854775808")]
        [TestCase("-0x9223372036854775808L")]
        public void OversizedHexadecimalMagnitudeIsRejectedEvenWhenNegated(string formula)
        {
            var context = new ExpressionContext();
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));
        }
    }
}
