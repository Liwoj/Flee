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
        public void CompilesBothPathsAcrossALongBranch()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;
            context.Variables["skip"] = true;
            context.Variables["amount"] = 2;
            var sum = string.Join(" + ", Enumerable.Repeat("amount", 40));
            var expression = context.CompileGeneric<int>($"if(skip, 7, {sum})");

            Assert.That(expression.Evaluate(), Is.EqualTo(7));
            context.Variables["skip"] = false;
            Assert.That(expression.Evaluate(), Is.EqualTo(80));
        }
    }
}
