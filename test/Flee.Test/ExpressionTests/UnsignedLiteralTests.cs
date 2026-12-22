using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class UnsignedLiteralTests
    {
        [TestCase("2147483646U", 2147483646U)]
        [TestCase("2147483647U", 2147483647U)]
        [TestCase("2147483648U", 2147483648U)]
        [TestCase("2432696330U", 2432696330U)]
        [TestCase("4294967295U", uint.MaxValue)]
        [TestCase("2147483648", 2147483648U)]
        [TestCase("4294967296U", 4294967296UL)]
        [TestCase("18446744073709551615UL", ulong.MaxValue)]
        [TestCase("4294967295L", 4294967295L)]
        public void PreservesTypeAndValueAcrossIntegerBoundaries(string literal, object expected)
        {
            var result = new ExpressionContext().CompileDynamic(literal).Evaluate();

            Assert.That(result, Is.TypeOf(expected.GetType()));
            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("2432696330L = 2432696330L")]
        [TestCase("4294967295U > 2147483647U")]
        [TestCase("2147483647U < 2147483648U")]
        [TestCase("18446744073709551615UL > 0UL")]
        public void ComparesLargeLiteralsWithoutLosingTheHighBit(string formula)
        {
            var result = new ExpressionContext().CompileGeneric<bool>(formula).Evaluate();

            Assert.That(result, Is.True);
        }

        [Test]
        public void RejectsValuesAboveUInt64MaxValue()
        {
            var context = new ExpressionContext();

            var error = Assert.Throws<ExpressionCompileException>(
                () => context.CompileDynamic("18446744073709551616U"));

            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.ConstantOverflow));
        }
    }
}
