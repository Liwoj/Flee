using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class InstanceMethodTests
    {
        [TestCase("abc", true)]
        [TestCase("xyz", false)]
        public void EqualsBindsToTheStringInstanceOverload(string name, bool expected)
        {
            var context = new ExpressionContext();
            context.Variables["name"] = name;

            var result = context.CompileDynamic("\"abc\".Equals(name)").Evaluate();

            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
