using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class UnsignedComparisonTests
    {
        [TestCase("9223372036854775807UL > 0U", true)]
        [TestCase("9223372036854775808UL > 0U", true)]
        [TestCase("0U < 9223372036854775808UL", true)]
        [TestCase("18446744073709551615UL <= 1U", false)]
        [TestCase("1U >= 18446744073709551615UL", false)]
        [TestCase("4294967295U > low", true)]
        [TestCase("low < 2147483648U", true)]
        [TestCase("4294967295U > -1", true)]
        [TestCase("-1L >= 4294967295U", false)]
        public void OrderingUsesThePromotedType(string formula, bool expected)
        {
            var context = new ExpressionContext();
            context.Variables["low"] = (byte)1;

            Assert.That(context.CompileGeneric<bool>(formula).Evaluate(), Is.EqualTo(expected));
        }
    }
}
