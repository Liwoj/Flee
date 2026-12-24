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
            var result = GetExpressionContext().CompileDynamic("Sub.SayHello(true)").Evaluate();
            Assert.That(result, Is.EqualTo("Hello dear SubWorld"));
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

        [Test]
        public void InstanceMethodTakesPrecedenceOverEquallyScoredExtensionMethod()
        {
            var target = new PrecedenceTarget();
            var context = new ExpressionContext(target);
            context.Imports.AddType(typeof(PrecedenceExtensionsA));
            context.Imports.AddType(typeof(PrecedenceExtensionsB));
            context.Variables["t"] = target;

            using (Assert.EnterMultipleScope())
            {
                // Exact-signature instance method beats extension method (member access and owner)
                Assert.That(context.CompileGeneric<string>("t.Ping(1)").Evaluate(), Is.EqualTo("instance:1"));
                Assert.That(context.CompileGeneric<string>("Ping(1)").Evaluate(), Is.EqualTo("instance:1"));

                // Applicable wider instance method beats narrower extension method (C# rule)
                Assert.That(context.CompileGeneric<string>("t.Widen(1)").Evaluate(), Is.EqualTo("instance-long:1"));

                // Inaccessible private instance method does not shadow accessible extension method
                Assert.That(context.CompileGeneric<string>("t.Hidden(1)").Evaluate(), Is.EqualTo("ext-hidden:1"));

                // Extension-only overload still binds
                Assert.That(context.CompileGeneric<string>("t.Ping(\"ok\")").Evaluate(), Is.EqualTo("ext-str:ok"));

                // Static methods on the receiver type do not shadow applicable extension methods
                Assert.That(context.CompileGeneric<string>("t.StaticExact(1)").Evaluate(), Is.EqualTo("ext-static-exact:1"));
                Assert.That(context.CompileGeneric<string>("t.StaticWide(1)").Evaluate(), Is.EqualTo("ext-static-wide:1"));

                // Static-only method called through an instance preserves its TypeMismatch diagnostic
                var staticOnlyEx = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("t.StaticOnly(1)"));
                Assert.That(staticOnlyEx?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

                // Two equally scored extension methods remain ambiguous
                var ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("t.Ambiguous(1)"));
                Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
            }
        }
    }

    public sealed class PrecedenceTarget
    {
        public string Ping(int x) => $"instance:{x}";
        public string Widen(long x) => $"instance-long:{x}";
        private string Hidden(int x) => $"private:{x}";
        public static string StaticExact(int x) => $"static-exact:{x}";
        public static string StaticWide(long x) => $"static-wide:{x}";
        public static string StaticOnly(int x) => $"static-only:{x}";
    }

    public static class PrecedenceExtensionsA
    {
        public static string Ping(this PrecedenceTarget target, int x) => $"ext:{x}";
        public static string Ping(this PrecedenceTarget target, string s) => $"ext-str:{s}";
        public static string Widen(this PrecedenceTarget target, int x) => $"ext-int:{x}";
        public static string Hidden(this PrecedenceTarget target, int x) => $"ext-hidden:{x}";
        public static string StaticExact(this PrecedenceTarget target, int x) => $"ext-static-exact:{x}";
        public static string StaticWide(this PrecedenceTarget target, int x) => $"ext-static-wide:{x}";
        public static string Ambiguous(this PrecedenceTarget target, int x) => $"extA:{x}";
    }

    public static class PrecedenceExtensionsB
    {
        public static string Ambiguous(this PrecedenceTarget target, int x) => $"extB:{x}";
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
