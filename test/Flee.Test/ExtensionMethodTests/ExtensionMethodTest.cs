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

        [Test]
        public void ValueTypeExtensionMethodsAndReceiverConversionsEvaluateCorrectly()
        {
            var context = new ExpressionContext();
            context.Imports.AddType(typeof(ValueTypeExtensions));
            context.Variables["x"] = 21;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<int>("x.DoubleIt()").Evaluate(), Is.EqualTo(42));
                Assert.That(context.CompileGeneric<int>("x.DoubleIt().DoubleIt()").Evaluate(), Is.EqualTo(84));
                Assert.That(context.CompileGeneric<string>("x.DoubleIt().ToString()").Evaluate(), Is.EqualTo("42"));
                Assert.That(context.CompileGeneric<long>("x.AsLong()").Evaluate(), Is.EqualTo(21L));
                Assert.That(context.CompileGeneric<string>("x.AsObj()").Evaluate(), Is.EqualTo("21"));
                Assert.That(context.CompileGeneric<int>("(21).DoubleIt()").Evaluate(), Is.EqualTo(42));
                Assert.That(context.CompileGeneric<long>("(21).AsLong()").Evaluate(), Is.EqualTo(21L));
                Assert.That(context.CompileGeneric<string>("(21).AsObj()").Evaluate(), Is.EqualTo("21"));
            }
        }

        [Test]
        public void ValueTypeOwnerExtensionMethodsAndReceiverConversionsEvaluateCorrectly()
        {
            var context = new ExpressionContext(new ValueOwner(21));
            context.Imports.AddType(typeof(ValueTypeExtensions));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(context.CompileGeneric<int>("DoubleOwner()").Evaluate(), Is.EqualTo(42));
                Assert.That(context.CompileGeneric<long>("AsLong()").Evaluate(), Is.EqualTo(21L));
                Assert.That(context.CompileGeneric<string>("AsObj()").Evaluate(), Is.EqualTo("ValueOwner(21)"));
            }
        }
    }

    public readonly struct ValueOwner
    {
        public int Value { get; }

        public ValueOwner(int value)
        {
            Value = value;
        }

        public static implicit operator long(ValueOwner owner) => owner.Value;

        public override string ToString() => $"ValueOwner({Value})";
    }

    public static class ValueTypeExtensions
    {
        public static int DoubleIt(this int x) => x * 2;
        public static int DoubleOwner(this ValueOwner owner) => owner.Value * 2;
        public static long AsLong(this long x) => x;
        public static string AsObj(this object o) => o?.ToString() ?? string.Empty;
    }
}
