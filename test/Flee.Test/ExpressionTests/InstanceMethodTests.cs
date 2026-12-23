using System;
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

        [Test]
        public void GetTypeUsesTheActualReceiverForBothValueAndReferenceTypes()
        {
            var context = new ExpressionContext();
            context.Variables["number"] = 42;
            context.Variables["text"] = "abc";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileDynamic("number.GetType()").Evaluate(), Is.EqualTo(typeof(int)));
                Assert.That(context.CompileDynamic("text.GetType()").Evaluate(), Is.EqualTo(typeof(string)));
            }
        }

        [Test]
        public void GetTypeSuppliesTheElementTypeForArrayCreation()
        {
            var context = new ExpressionContext();
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(Math), "Math");
            context.Imports.AddType(typeof(Array), "Array");

            var array = context.CompileDynamic("Array.CreateInstance(Math.PI.GetType(), 3)").Evaluate();

            Assert.That(array, Is.TypeOf<double[]>());
            Assert.That(array, Has.Length.EqualTo(3));
        }
    }
}
