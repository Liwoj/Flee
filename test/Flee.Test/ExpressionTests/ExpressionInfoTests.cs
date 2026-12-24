using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class ExpressionInfoTests
    {
        [Test]
        public void CaseSensitiveReferencesKeepDistinctNamesAndDeduplicateRepeatedUses()
        {
            var context = new ExpressionContext();
            context.Options.CaseSensitive = true;
            context.Variables["x"] = 2;
            context.Variables["X"] = 3;
            var expression = context.CompileDynamic("x + X + x");

            Assert.That(expression.Evaluate(), Is.EqualTo(7));
            Assert.That(expression.Info.GetReferencedVariables(), Is.EquivalentTo(new[] { "x", "X" }));
        }

        [Test]
        public void DefaultReferencesDeduplicateCaseVariants()
        {
            var context = new ExpressionContext();
            context.Variables["x"] = 2;
            var expression = context.CompileGeneric<int>("x + X + x");

            Assert.That(expression.Evaluate(), Is.EqualTo(6));
            Assert.That(expression.Info.GetReferencedVariables(), Has.Length.EqualTo(1));
        }
    }
}
