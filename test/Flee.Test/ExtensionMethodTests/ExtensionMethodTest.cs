using NUnit.Framework;

namespace Flee.ExtensionMethodTests
{
    using Flee.ExtensionMethodTests.ExtensionMethodTestData;
    using global::Flee.PublicTypes;
    using global::Flee.Test.Infrastructure;

    /// <summary>The extension method test.</summary>
    [TestFixture]
    public class ExtensionMethodTest : ExpressionTests
    {
        [Test]
        public void TestExtensionMethodCallOnOwner()
        {
            var result = GetExpressionContext().CompileDynamic("SayHello()").Evaluate();
            Assert.That(result, Is.EqualTo("Hello World"));
        }

        [Test]
        public void TestExtensionMethodCallOnProperty()
        {
            var result = GetExpressionContext().CompileDynamic("Sub.SayHello()").Evaluate();
            Assert.That(result, Is.EqualTo("Hello SubWorld"));
        }

        [Test]
        public void TestExtensionMethodCallOnOwnerWithArguments()
        {
            var result = GetExpressionContext().CompileDynamic("SayHello(\"!!!\")").Evaluate();
            Assert.That(result, Is.EqualTo("Hello World!!!"));
        }

        [Test]
        public void TestExtensionMethodCallOnOwnerWithArgumentsOnOverload()
        {
            var result = GetExpressionContext().CompileDynamic("SayHello(true)").Evaluate();
            Assert.That(result, Is.EqualTo("Hello dear World"));
        }

        [Test]
        public void TestExtensionMethodCallOnOwnerWithArgumentsOnClassOverload()
        {
            var result = GetExpressionContext().CompileDynamic("SayHello(2)").Evaluate();
            Assert.That(result, Is.EqualTo("hello hello World"));
        }

        [Test]
        public void TestExtensionMethodCallOnPropertyWithArguments()
        {
            var result = GetExpressionContext().CompileDynamic("Sub.SayHello(\"!!!\")").Evaluate();
            Assert.That(result, Is.EqualTo("Hello SubWorld!!!"));
        }

        [Test]
        public void TestExtensionMethodCallOnPropertyWithArgumentsOnClassOverload()
        {
            var result = GetExpressionContext().CompileDynamic("Sub.SayHello(2)").Evaluate();
            Assert.That(result, Is.EqualTo("hello hello SubWorld"));
        }

        [Test]
        public void TestExtensionMethodCallOnPropertyWithArgumentsOnOverload()
        {
            var result = GetExpressionContext().CompileDynamic("Sub.SayHello(\"!!!\")").Evaluate();
            Assert.That(result, Is.EqualTo("Hello SubWorld!!!"));
        }

        /// <summary>
        /// check that methods are not ambiguous.
        /// </summary>
        [Test]
        public void TestExtensionMethodMatchArguments()
        {
            var result = GetExpressionContext().CompileDynamic("MatchParams(1, 2.3f, 2.3)").Evaluate();
            Assert.That(result, Is.EqualTo("FFD"));
            result = GetExpressionContext().CompileDynamic("MatchParams(3.4,4.4,2.3)").Evaluate();
            Assert.That(result, Is.EqualTo("DDD"));
            result = GetExpressionContext().CompileDynamic("MatchParams(1,2,3)").Evaluate();
            Assert.That(result, Is.EqualTo("III"));
            result = GetExpressionContext().CompileDynamic("MatchParams(1u,2,3)").Evaluate();
            Assert.That(result, Is.EqualTo("UII"));
        }


        private static ExpressionContext GetExpressionContext()
        {
            var expressionOwner = new TestData { Id = "World" };
            var context = new ExpressionContext(expressionOwner);
            context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
            context.Imports.AddType(typeof(TestDataExtensions));
            return context;
        }
    }
}
