using Flee.ExtensionMethodTests.ExtensionMethodTestData;
using global::Flee.PublicTypes;

namespace Flee.ExtensionMethodTests;

/// <summary>The extension method test.</summary>
[TestFixture]
public class ExtensionMethodTest
{
    [Test]
    public void TestExtensionMethodCallOnOwner()
    {
        object result = GetExpressionContext().CompileDynamic("SayHello()").Evaluate();
        Assert.That(result, Is.EqualTo("Hello World"));
    }

    [Test]
    public void TestExtensionMethodCallOnProperty()
    {
        object result = GetExpressionContext().CompileDynamic("Sub.SayHello()").Evaluate();
        Assert.That(result, Is.EqualTo("Hello SubWorld"));
    }

    [Test]
    public void TestExtensionMethodCallOnOwnerWithArguments()
    {
        object result = GetExpressionContext().CompileDynamic("SayHello(\"!!!\")").Evaluate();
        Assert.That(result, Is.EqualTo("Hello World!!!"));
    }

    [Test]
    public void TestExtensionMethodCallOnOwnerWithArgumentsOnOverload()
    {
        object result = GetExpressionContext().CompileDynamic("SayHello(true)").Evaluate();
        Assert.That(result, Is.EqualTo("Hello dear World"));
    }

    [Test]
    public void TestExtensionMethodCallOnOwnerWithArgumentsOnClassOverload()
    {
        object result = GetExpressionContext().CompileDynamic("SayHello(2)").Evaluate();
        Assert.That(result, Is.EqualTo("hello hello World"));
    }

    [Test]
    public void TestExtensionMethodCallOnPropertyWithArguments()
    {
        object result = GetExpressionContext().CompileDynamic("Sub.SayHello(\"!!!\")").Evaluate();
        Assert.That(result, Is.EqualTo("Hello SubWorld!!!"));
    }

    [Test]
    public void TestExtensionMethodCallOnPropertyWithArgumentsOnClassOverload()
    {
        object result = GetExpressionContext().CompileDynamic("Sub.SayHello(2)").Evaluate();
        Assert.That(result, Is.EqualTo("hello hello SubWorld"));
    }

    [Test]
    public void TestExtensionMethodCallOnPropertyWithArgumentsOnOverload()
    {
        object result = GetExpressionContext().CompileDynamic("Sub.SayHello(true)").Evaluate();
        Assert.That(result, Is.EqualTo("Hello dear SubWorld"));
    }

    /// <summary>
    /// check that methods are not ambiguous.
    /// </summary>
    [Test]
    public void TestExtensionMethodMatchArguments()
    {
        object result = GetExpressionContext().CompileDynamic("MatchParams(1, 2.3f, 2.3)").Evaluate();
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
            ExpressionCompileException? staticOnlyEx = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("t.StaticOnly(1)"));
            Assert.That(staticOnlyEx?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

            // Two equally scored extension methods remain ambiguous
            ExpressionCompileException? ex = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("t.Ambiguous(1)"));
            Assert.That(ex?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
        }
    }

    [TestCase("prefix.Total(10, 4, 5)")]
    [TestCase("Ext.Total(prefix, 10, 4, 5)")]
    [TestCase("Total(prefix, 10, 4, 5)")]
    [TestCase("prefix.Total(10, arr)")]
    [TestCase("Ext.Total(prefix, 10, arr)")]
    public void ParamsWithFixedArgument_BindsExpandedAndExplicitArrays(string formula)
    {
        ExpressionContext context = CreateTotalContext();

        Assert.That(context.CompileGeneric<string>(formula).Evaluate(), Is.EqualTo("sum=19"));
    }

    [TestCase("prefix.Total(false, 4, 5)")]
    [TestCase("Ext.Total(prefix, false, 4, 5)")]
    [TestCase("prefix.Total(10, 4, false)")]
    [TestCase("Ext.Total(prefix, 10, 4, false)")]
    public void ParamsWithFixedArgument_RejectsInvalidFixedOrExpandedArgument(string formula)
    {
        ExpressionContext context = CreateTotalContext();

        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    private static ExpressionContext CreateTotalContext()
    {
        var context = new ExpressionContext("owner");
        context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(ParamsExtensions));
        context.Imports.AddType(typeof(ParamsExtensions), "Ext");
        context.Variables["prefix"] = "sum=";
        context.Variables["arr"] = new[] { 4, 5 };
        return context;
    }

    [Test]
    public void ParamsExtensionMethodsBindAndEvaluateCorrectly()
    {
        var context = new ExpressionContext(new ValueOwner(10));
        context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(ParamsExtensions));
        context.Imports.AddType(typeof(ParamsExtensions), "Ext");
        context.Variables["x"] = 10;
        context.Variables["arr"] = new[] { 4, 5 };
        context.Variables["prefix"] = "pre";

        using (Assert.EnterMultipleScope())
        {
            // Zero, one, multiple, and explicit array params arguments on value-type receiver
            Assert.That(context.CompileGeneric<int>("x.SumWith()").Evaluate(), Is.EqualTo(10));
            Assert.That(context.CompileGeneric<int>("x.SumWith(1)").Evaluate(), Is.EqualTo(11));
            Assert.That(context.CompileGeneric<int>("x.SumWith(1, 2, 3)").Evaluate(), Is.EqualTo(16));
            Assert.That(context.CompileGeneric<int>("x.SumWith(arr)").Evaluate(), Is.EqualTo(19));

            // Receiver implicit conversion (ValueOwner -> long) with owner call and member call
            Assert.That(context.CompileGeneric<long>("SumLong(1, 2, 3)").Evaluate(), Is.EqualTo(16L));
            Assert.That(context.CompileGeneric<long>("x.SumLong(1, 2)").Evaluate(), Is.EqualTo(13L));

            // Fixed parameter + params array
            Assert.That(context.CompileGeneric<string>("prefix.JoinWith(\"-\")").Evaluate(), Is.EqualTo("pre:"));
            Assert.That(context.CompileGeneric<string>("prefix.JoinWith(\"-\", 1, \"a\")").Evaluate(), Is.EqualTo("pre:1-a"));

            // Missing required fixed parameter fails cleanly
            ExpressionCompileException? missingFixed = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("prefix.JoinWith()"));
            Assert.That(missingFixed?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            // Qualified static call still binds as regular static params method even when
            // the expression owner (ValueOwner -> long) is compatible with parameters[0]
            Assert.That(context.CompileGeneric<long>("Ext.SumLong(100, 1, 2)").Evaluate(), Is.EqualTo(103L));

            // Fixed extension overload beats expanded params overload on equal argument widening
            Assert.That(context.CompileGeneric<string>("x.Wide(1, 2)").Evaluate(), Is.EqualTo("fixed:13"));

            // Receiver specificity breaks ties between params extension overloads
            Assert.That(context.CompileGeneric<string>("x.Pick(1, 2)").Evaluate(), Is.EqualTo("int:13"));
        }

        // DefaultExpressionOwner must not act as an implicit `this object` extension receiver
        // for root-imported static calls
        var defaultContext = new ExpressionContext();
        defaultContext.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        defaultContext.Imports.AddType(typeof(ParamsExtensions));
        Assert.That(defaultContext.CompileGeneric<int>("CountArgs(100, 1, 2)").Evaluate(), Is.EqualTo(2));
    }

    [Test]
    public void NonMatchingExtensionMethodOnInstanceReceiverThrowsUndefinedNameNotTypeMismatch()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(ParamsExtensions));
        context.Variables["myInt"] = 123;

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? nonParamsErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("myInt.StrOnly(\"hi\", 1)"));
            Assert.That(nonParamsErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? paramsErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("myInt.JoinWith(\"pre\", \"-\", 1, 2)"));
            Assert.That(paramsErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }
    }
}

public static class ParamsExtensions
{
    public static string Total(this string prefix, int start, params int[] values) => prefix + SumWith(start, values);

    public static int StrOnly(this string s, int x) => s.Length + x;
    public static int SumWith(this int x, params int[] values)
    {
        int total = x;
        foreach (int v in values)
        {
            total += v;
        }
        return total;
    }

    public static long SumLong(this long x, params int[] values)
    {
        long total = x;
        foreach (int v in values)
        {
            total += v;
        }
        return total;
    }

    public static string JoinWith(this string prefix, string separator, params object[] values)
    {
        return prefix + ":" + string.Join(separator, values);
    }

    public static int CountArgs(this object receiver, params object[] values) => values.Length;

    public static string Wide(this int x, long a, long b) => $"fixed:{x + a + b}";
    public static string Wide(this int x, params long[] values)
    {
        long total = x;
        foreach (long v in values)
        {
            total += v;
        }
        return $"params:{total}";
    }

    public static string Pick(this int x, params int[] values) => $"int:{SumWith(x, values)}";
    public static string Pick(this long x, params int[] values) => $"long:{SumLong(x, values)}";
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
