using System.Collections.Generic;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Test.ExpressionTests
{
    [TestFixture]
    public class VariableCollectionTests
    {
        [Test]
        public void PairOperationsRequireBothTheNameAndTheCurrentValue()
        {
            var variables = new ExpressionContext().Variables;
            variables["amount"] = 123;
            ICollection<KeyValuePair<string, object>> pairs = variables;
            var stale = new KeyValuePair<string, object>("amount", 999);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pairs.Contains(stale), Is.False);
                Assert.That(pairs.Remove(stale), Is.False);
                Assert.That(variables.ContainsKey("amount"), Is.True);
            }

            var matching = new KeyValuePair<string, object>("AMOUNT", 123);
            Assert.That(pairs.Contains(matching), Is.True);
            Assert.That(pairs.Remove(matching), Is.True);
            Assert.That(variables.ContainsKey("amount"), Is.False);
            Assert.That(pairs.Remove(matching), Is.False);
        }

        [Test]
        public void PairWithNullValueDistinguishesDeclaredAndMissingVariables()
        {
            var variables = new ExpressionContext().Variables;
            variables.DefineVariable("text", typeof(string));
            ICollection<KeyValuePair<string, object>> pairs = variables;
            var pair = new KeyValuePair<string, object>("text", null!);

            Assert.That(pairs.Contains(pair), Is.True);
            Assert.That(pairs.Remove(pair), Is.True);
            Assert.That(pairs.Contains(pair), Is.False);
        }
    }
}
