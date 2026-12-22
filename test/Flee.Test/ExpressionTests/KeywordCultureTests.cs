using System.Globalization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class KeywordCultureTests
    {
        [TestCase("IF(true, 1, 2)")]
        [TestCase("If(true, 1, 2)")]
        [TestCase("if(true, 1, 2)")]
        [TestCase("if(2 IN (1, 2), 1, 2)")]
        [SetCulture("tr-TR")]
        public void InvariantSyntaxRecognizesKeywordsOnATurkishThread(string formula)
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            Assert.That(context.CompileGeneric<int>(formula).Evaluate(), Is.EqualTo(1));
        }

        [Test, SetCulture("tr-TR")]
        public void LocalizedSeparatorsAndCaseSensitiveIdentifiersRemainIndependentOfKeywords()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = new CultureInfo("de-DE", false);
            context.Options.CaseSensitive = true;
            context.Variables["Item"] = 1;
            context.Variables["item"] = 2;

            var expression = context.CompileDynamic("IF(Item < item; 1,5; 2,5)");

            Assert.That(expression.Evaluate(), Is.EqualTo(1.5));
        }

        [Test, SetCulture("en-US")]
        public void InvariantSyntaxWorksInTheControlCulture()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = CultureInfo.InvariantCulture;

            Assert.That(context.CompileDynamic("IF(2 IN (1, 2), 1, 2)").Evaluate(), Is.EqualTo(1));
        }
    }
}
