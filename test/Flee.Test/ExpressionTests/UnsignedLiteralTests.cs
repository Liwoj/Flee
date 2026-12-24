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

        [TestCase("42", 42.0d)]
        [TestCase("42f", 42.0f)]
        [TestCase("42m", 42)]
        [TestCase("42u", 42U)]
        [TestCase("42L", 42L)]
        [TestCase("42UL", 42UL)]
        [TestCase("42LU", 42UL)]
        [TestCase("0x2A", 42)]
        public void IntegersAsDoublesOnlyConvertsUnsuffixedDecimalIntegers(string literal, object expected)
        {
            var context = new ExpressionContext();
            context.Options.IntegersAsDoubles = true;

            var result = context.CompileDynamic(literal).Evaluate();
            if (literal == "42m")
            {
                Assert.That(result, Is.TypeOf<decimal>());
                Assert.That(result, Is.EqualTo(42m));
            }
            else
            {
                Assert.That(result, Is.TypeOf(expected.GetType()));
                Assert.That(result, Is.EqualTo(expected));
            }
        }
    }
}
