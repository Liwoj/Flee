using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class BindingTests
{
    public class Owner
    {
        public int Quantity { get; set; }
        public int WriteOnly { set { Quantity = value; } }
        public int this[int index] { set { Quantity = value; } }
        public int Price = 3;
        public const string? NullStringConst = null;
        public const object? NullObjectConst = null;
        public static string Label => "abc";
        public static int Sum(params int[] values) => values.Sum();
        public static decimal Sum(params decimal[] values) => values.Sum();
        public static int Combine(int a) => a;
        public static int Combine(int a, int b, params object[] rest) => a + b + rest.Length;
        public static int OnlyParamsWithFixed(int a, int b, params object[] rest) => a + b + rest.Length;
        public static string EchoObject(object value) => value?.ToString() ?? string.Empty;
        public static string PickOverload(object value) => "object";
        public static string PickOverload(IComparable value) => "interface";
        public static string PickBaseInterface(object value) => "object";
        public static string PickBaseInterface(System.Collections.IEnumerable value) => "enumerable";
        public static string PickArrayOverload(object value) => "object";
        public static string PickArrayOverload(Array value) => "array";
        public static string PickArrayOverload(object[] value) => "object[]";
        public static string PickElementArrayOverload(object[] value) => "object[]";
        public static string PickElementArrayOverload(IComparable[] value) => "IComparable[]";
        public static int CountObjects(object[] values) => values.Length;
        public static int Twice(int value) => 2 * value;
        public void Reset() => Quantity = 0;
        private int Hidden() => 1;
    }

    [Test]
    public void BuiltinImportsExposeNumericLimitsAndStaticFields()
    {
        var context = new ExpressionContext();
        context.Imports.ImportBuiltinTypes();

        Assert.That(context.CompileDynamic("int.MinValue").Evaluate(), Is.EqualTo(int.MinValue));
        Assert.That(context.CompileDynamic("uint.MaxValue").Evaluate(), Is.EqualTo(uint.MaxValue));
        Assert.That(context.CompileDynamic("long.MinValue").Evaluate(), Is.EqualTo(long.MinValue));
        Assert.That(context.CompileDynamic("ulong.MaxValue").Evaluate(), Is.EqualTo(ulong.MaxValue));
        Assert.That(context.CompileDynamic("single.MaxValue").Evaluate(), Is.EqualTo(float.MaxValue));
        Assert.That(context.CompileDynamic("string.Empty.Length").Evaluate(), Is.Zero);
    }

    [Test]
    public void OwnerFieldsAndPropertiesAreReadAtEvaluation()
    {
        var owner = new Owner { Quantity = 2 };
        IDynamicExpression expression = new ExpressionContext(owner).CompileDynamic("Quantity * Price");
        Assert.That(expression.Evaluate(), Is.EqualTo(6));

        owner.Quantity = 4;
        owner.Price = 5;
        Assert.That(expression.Evaluate(), Is.EqualTo(20));
    }

    [Test]
    public void ImportedOverloadsBindToScalarsAndExistingArrays()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(Owner), "tools");
        context.Variables["values"] = new[] { 1, 3, 5 };

        object integers = context.CompileDynamic("tools.Sum(1, 2)").Evaluate();
        object decimals = context.CompileDynamic("tools.Sum(1.25M, 2.5M)").Evaluate();

        Assert.That(integers, Is.TypeOf<int>());
        Assert.That(integers, Is.EqualTo(3));
        Assert.That(decimals, Is.TypeOf<decimal>());
        Assert.That(decimals, Is.EqualTo(3.75m));
        Assert.That(context.CompileDynamic("tools.Sum(values)").Evaluate(), Is.EqualTo(9));
        Assert.That(context.CompileDynamic("tools.Label.Length").Evaluate(), Is.EqualTo(3));
    }

    [Test]
    public void SingleMethodImportDoesNotExposeOtherMembers()
    {
        var context = new ExpressionContext();
        context.Imports.AddMethod(nameof(Owner.Twice), typeof(Owner), "tools");

        Assert.That(context.CompileDynamic("tools.Twice(4)").Evaluate(), Is.EqualTo(8));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("tools.Label"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        MethodInfo instanceMethod = typeof(Owner).GetMethod(nameof(Owner.Reset))!;
        Assert.Throws<ArgumentException>(() => context.Imports.AddMethod(instanceMethod, "tools"));
    }

    [TestCase("Reset()", CompileExceptionReason.FunctionHasNoReturnValue)]
    [TestCase("Sum()", CompileExceptionReason.AmbiguousMatch)]
    [TestCase("Twice(true)", CompileExceptionReason.UndefinedName)]
    public void InvalidCallsFailDuringBinding(string formula, CompileExceptionReason expected)
    {
        var context = new ExpressionContext(new Owner());
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error!.Reason, Is.EqualTo(expected));
    }

    [Test]
    public void NonPublicOwnerMethodRequiresExplicitAccess()
    {
        var context = new ExpressionContext(new Owner());
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Hidden()"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

        context.Options.OwnerMemberAccess |= BindingFlags.NonPublic;
        Assert.That(context.CompileDynamic("Hidden()").Evaluate(), Is.EqualTo(1));
    }

    [Test]
    public void OnDemandFunctionReceivesCurrentArgumentsAndMustReturnTheDeclaredType()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["amount"] = 5;
        context.Variables.ResolveFunction += (_, args) =>
        {
            if (args.FunctionName == "adjust" && args.ArgumentTypes.SequenceEqual(new[] { typeof(int), typeof(string) }))
            {
                args.ReturnType = typeof(int);
            }
        };
        context.Variables.InvokeFunction += (_, args) =>
        {
            if (args.FunctionName == "adjust" && (string)args.Arguments[1] == "net")
            {
                args.Result = (int)args.Arguments[0] * 2;
            }
        };

        IDynamicExpression expression = context.CompileDynamic("adjust(amount, \"net\")");
        Assert.That(expression.Evaluate(), Is.EqualTo(10));
        context.Variables["amount"] = 7;
        Assert.That(expression.Evaluate(), Is.EqualTo(14));
        context.Variables.InvokeFunction += (_, args) => args.Result = "wrong type";
        Assert.Throws<ArgumentException>(() => expression.Evaluate());
    }

    [Test]
    public void ParamArrayOverloadsWithMoreFixedParametersDoNotCrashShorterCalls()
    {
        var context = new ExpressionContext(new Owner());
        context.Options.ParseCulture = CultureInfo.InvariantCulture;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("Combine(7)").Evaluate(), Is.EqualTo(7));
            Assert.That(context.CompileGeneric<int>("Combine(3, 4)").Evaluate(), Is.EqualTo(7));
            Assert.That(context.CompileGeneric<int>("Combine(3, 4, \"x\", \"y\")").Evaluate(), Is.EqualTo(9));

            ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("OnlyParamsWithFixed(1)"));
            Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }
    }

    [Test]
    public void InterfaceAndCovariantArrayArgumentsScoreWithoutNullReferenceException()
    {
        var context = new ExpressionContext(new Owner());
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(string), "String");
        context.Variables.DefineVariable("item", typeof(IComparable));
        context.Variables["item"] = 42;
        context.Variables.DefineVariable("list", typeof(System.Collections.IList));
        context.Variables["list"] = new[] { 1, 2 };
        context.Variables["names"] = new[] { "a", "b" };

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<string>("EchoObject(item)").Evaluate(), Is.EqualTo("42"));
            Assert.That(context.CompileGeneric<string>("String.Format(\"{0}\", item)").Evaluate(), Is.EqualTo("42"));
            Assert.That(context.CompileGeneric<string>("PickOverload(item)").Evaluate(), Is.EqualTo("interface"));
            Assert.That(context.CompileGeneric<string>("PickBaseInterface(list)").Evaluate(), Is.EqualTo("enumerable"));
            Assert.That(context.CompileGeneric<int>("CountObjects(names)").Evaluate(), Is.EqualTo(2));
            Assert.That(context.CompileGeneric<string>("PickArrayOverload(names)").Evaluate(), Is.EqualTo("object[]"));
            Assert.That(context.CompileGeneric<string>("PickElementArrayOverload(names)").Evaluate(), Is.EqualTo("IComparable[]"));
        }
    }

    [Test]
    public void ImportedDateTimeConstant_PreservesReflectedTicksAndKind()
    {
        var name = new AssemblyName("ImportedConstants");
#if NETFRAMEWORK
        AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#else
        var assembly = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#endif
        TypeBuilder builder = assembly.DefineDynamicModule("M").DefineType("Constants", TypeAttributes.Public);
        DateTime stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(123);
        const FieldAttributes attributes = FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal;
        builder.DefineField("Stamp", typeof(DateTime), attributes).SetConstant(stamp);
        Type host = builder.CreateType()!;
        // Constant metadata stores ticks only. Preserve the kind supplied by reflection.
        var reflected = (DateTime)host.GetField("Stamp")!.GetValue(null)!;
        var context = new ExpressionContext();
        context.Imports.AddType(host, "H");

        object actual = context.CompileDynamic("H.Stamp").Evaluate();
        long ticks = context.CompileGeneric<long>("H.Stamp.Ticks").Evaluate();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(actual, Is.EqualTo(stamp));
            Assert.That(((DateTime)actual).Kind, Is.EqualTo(reflected.Kind));
            Assert.That(ticks, Is.EqualTo(stamp.Ticks));
        }
    }

    [Test]
    public void ImportedConstants_PreserveIntegerAndEnumValues()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(int), "Number");
        context.Imports.AddType(typeof(DayOfWeek), "Day");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileDynamic("Number.MaxValue").Evaluate(), Is.EqualTo(int.MaxValue));
            Assert.That(context.CompileDynamic("Day.Friday").Evaluate(), Is.EqualTo(DayOfWeek.Friday));
        }
    }

    [Test]
    public void NullConstFieldsCompileAndEvaluateToNull()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Owner), "Owner");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<string?>("Owner.NullStringConst").Evaluate(), Is.Null);
            Assert.That(context.CompileGeneric<object?>("Owner.NullObjectConst").Evaluate(), Is.Null);
            Assert.That(context.CompileGeneric<bool>("Owner.NullStringConst = null").Evaluate(), Is.True);
        }
    }

    [Test]
    public void WriteOnlyMembersNamespaceIndexingAndInstanceOnDemandCallsFailCleanly()
    {
        var owner = new Owner();
        var context = new ExpressionContext(owner);
        context.Options.OwnerMemberAccess |= BindingFlags.NonPublic;
        context.Imports.AddType(typeof(Math), "ns");
        context.Variables["obj"] = owner;
        context.Variables["num"] = 123;
        context.Variables.ResolveFunction += (_, args) =>
        {
            if (args.FunctionName == "DynamicFunc" || args.FunctionName == "Indexer")
            {
                args.ReturnType = typeof(int);
            }
        };

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? writeOnlyProp = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("obj.WriteOnly"));
            Assert.That(writeOnlyProp?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? ownerWriteOnlyProp = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("WriteOnly"));
            Assert.That(ownerWriteOnlyProp?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? writeOnlyIndexer = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("obj[0]"));
            Assert.That(writeOnlyIndexer?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

            ExpressionCompileException? nonIndexable = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("num[0]"));
            Assert.That(nonIndexable?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

            ExpressionCompileException? nsIndexer = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("ns[0]"));
            Assert.That(nsIndexer?.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));

            ExpressionCompileException? instanceOnDemand = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("obj.DynamicFunc()"));
            Assert.That(instanceOnDemand?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }
    }

    [Test]
    public void ArrayExpressionOwnerCompilesAndEvaluatesMembers()
    {
        var context = new ExpressionContext(new[] { 10, 20, 30 });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("Length").Evaluate(), Is.EqualTo(3));
            Assert.That(context.CompileGeneric<int>("GetLength(0)").Evaluate(), Is.EqualTo(3));
            Assert.That(context.CompileGeneric<int>("Rank").Evaluate(), Is.EqualTo(1));
        }
    }

    [Test]
    public void CoreLibraryExpressionOwnersCompileAndEvaluatePublicMembers()
    {
        var dateContext = new ExpressionContext(new DateTime(2025, 3, 15));
        var stringContext = new ExpressionContext("hello");
        var intContext = new ExpressionContext(42);
        var listContext = new ExpressionContext(new System.Collections.Generic.List<int> { 1, 2, 3 });
        var bigIntContext = new ExpressionContext(new System.Numerics.BigInteger(12345));
        var runtimeTypeContext = new ExpressionContext(typeof(int));
        var privateGenericListContext = new ExpressionContext(new System.Collections.Generic.List<PrivateElement> { new PrivateElement(), new PrivateElement() });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(dateContext.CompileGeneric<int>("Year").Evaluate(), Is.EqualTo(2025));
            Assert.That(dateContext.CompileGeneric<int>("AddDays(5).Day").Evaluate(), Is.EqualTo(20));
            Assert.That(stringContext.CompileGeneric<int>("Length").Evaluate(), Is.EqualTo(5));
            Assert.That(stringContext.CompileGeneric<string>("ToUpperInvariant()").Evaluate(), Is.EqualTo("HELLO"));
            Assert.That(intContext.CompileGeneric<string>("ToString()").Evaluate(), Is.EqualTo("42"));
            Assert.That(listContext.CompileGeneric<int>("Count").Evaluate(), Is.EqualTo(3));
            Assert.That(bigIntContext.CompileGeneric<int>("Sign").Evaluate(), Is.EqualTo(1));
            Assert.That(runtimeTypeContext.CompileGeneric<string>("Name").Evaluate(), Is.EqualTo("Int32"));
            Assert.That(privateGenericListContext.CompileGeneric<int>("Count").Evaluate(), Is.EqualTo(2));
        }
    }

    private sealed class PrivateElement
    {
    }

    [Test]
    public void MemberAccessDoesNotPolluteWithNonExtensionRootImports()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(Math));
        context.Imports.AddType(typeof(MemberHolderExtensions));
        context.Variables["h"] = new MemberHolder();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("h.PI").Evaluate(), Is.EqualTo(42));
            Assert.That(context.CompileGeneric<int>("h.Abs(5)").Evaluate(), Is.EqualTo(105));
            Assert.That(context.CompileGeneric<string>("h.Tag()").Evaluate(), Is.EqualTo("tagged:42"));

            ExpressionCompileException? missingField = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("h.E"));
            Assert.That(missingField?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? missingMethod = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("h.Cos(0.0)"));
            Assert.That(missingMethod?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }
    }

    public sealed class MemberHolder
    {
        public int PI => 42;
        public int Abs(int x) => x + 100;
    }

    [Test]
    public void OpenGenericMethodsAreIgnoredDuringOverloadResolution()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(System.Linq.Enumerable));
        context.Imports.AddType(typeof(GenericMethodTargets));
        context.Imports.AddMethod(
            typeof(GenericMethodTargets).GetMethod(nameof(GenericMethodTargets.Echo))!.MakeGenericMethod(typeof(int)),
            "");

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? emptyErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Empty()"));
            Assert.That(emptyErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? onlyGenericErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("OnlyGeneric(1)"));
            Assert.That(onlyGenericErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? nullArgErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("GenericParam(null)"));
            Assert.That(nullArgErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            // Non-generic overload is selected without ambiguity against open generic overload.
            Assert.That(context.CompileGeneric<int>("Tag(7)").Evaluate(), Is.EqualTo(7));

            // Explicitly closed generic method remains callable.
            Assert.That(context.CompileGeneric<int>("Echo(42)").Evaluate(), Is.EqualTo(42));
        }
    }

    public static class GenericMethodTargets
    {
        public static int OnlyGeneric<T>(int x) => x;
        public static int GenericParam<T>(T x) => 0;
        public static int Tag<T>(int x) => -x;
        public static int Tag(int x) => x;
        public static T Echo<T>(T value) => value;
    }

    [Test]
    public void NullDoesNotMatchByRefOrPointerParameters()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(ByRefMethodTargets));
        context.Imports.AddType(typeof(System.Reflection.Pointer));

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? outErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("OutInt(null)"));
            Assert.That(outErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? refErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("RefString(null)"));
            Assert.That(refErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? inErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("InInt(null)"));
            Assert.That(inErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? ptrErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Box(null, null)"));
            Assert.That(ptrErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            // Reference-type overload is still chosen cleanly without colliding with ref overload.
            Assert.That(context.CompileGeneric<string>("Pick(null)").Evaluate(), Is.EqualTo("object"));
        }
    }

    public static class ByRefMethodTargets
    {
        public static int OutInt(out int x) { x = 1; return x; }
        public static int RefString(ref string s) => 0;
        public static int InInt(in int x) => x;
        public static string Pick(ref object value) => "ref";
        public static string Pick(object? value) => "object";
    }

    [Test]
    public void OnDemandFunctionReturningVoidThrowsFunctionHasNoReturnValue()
    {
        var context = new ExpressionContext();
        context.Variables.ResolveFunction += (_, args) => args.ReturnType = typeof(void);

        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("doNothing()"));
        Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.FunctionHasNoReturnValue));
    }

    [Test]
    public void CompileDynamic_IdenticalIndexersFromUnrelatedInterfaces_ReportsAmbiguousMatch()
    {
        var context = new ExpressionContext();
        context.Variables.DefineVariable("conflict", typeof(IConflictingInterface));
        context.Variables["conflict"] = new ConflictingImpl();

        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(
            () => context.CompileDynamic("conflict[0]"));

        Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
    }

    [Test]
    public void InterfaceVariablesResolveInheritedMembersIndexersAndObjectMethods()
    {
        var context = new ExpressionContext();
        context.Variables.DefineVariable("list", typeof(System.Collections.Generic.IList<int>));
        context.Variables["list"] = new System.Collections.Generic.List<int> { 10, 20 };

        context.Variables.DefineVariable("myList", typeof(IMyIntList));
        context.Variables["myList"] = new MyIntList { 7, 8 };

        context.Variables.DefineVariable("diamond", typeof(IDiamondInterface));
        context.Variables["diamond"] = new DiamondImpl();

        context.Variables.DefineVariable("conflict", typeof(IConflictingInterface));
        context.Variables["conflict"] = new ConflictingImpl();

        List<int>.Enumerator enumerator = new System.Collections.Generic.List<int> { 77 }.GetEnumerator();
        Assert.That(enumerator.MoveNext(), Is.True);
        context.Variables.DefineVariable("en", typeof(System.Collections.Generic.IEnumerator<int>));
        context.Variables["en"] = enumerator;

        context.Variables.DefineVariable("redecl", typeof(IRedeclaringInterface));
        context.Variables["redecl"] = new RedeclaringImpl();

        context.Variables.DefineVariable("variant", typeof(ICovariantConflict));
        context.Variables["variant"] = new CovariantConflictImpl();

        context.Variables.DefineVariable("genDerived", typeof(IDerivedWithGeneric));
        context.Variables["genDerived"] = new DerivedWithGenericImpl();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<int>("list.Count").Evaluate(), Is.EqualTo(2));
            Assert.That(context.CompileGeneric<bool>("list.Contains(20)").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<bool>("list.Contains(99)").Evaluate(), Is.False);
            Assert.That(context.CompileGeneric<Type>("list.GetType()").Evaluate(), Is.EqualTo(typeof(System.Collections.Generic.List<int>)));
            Assert.That(context.CompileGeneric<string>("list.ToString()").Evaluate(), Is.Not.Null);

            Assert.That(context.CompileGeneric<int>("myList[0]").Evaluate(), Is.EqualTo(7));
            Assert.That(context.CompileGeneric<int>("myList.Count").Evaluate(), Is.EqualTo(2));
            Assert.That(context.CompileGeneric<int>("diamond.Value").Evaluate(), Is.EqualTo(123));

            // Redeclared members on derived interfaces and object methods prefer the most-derived interface declaration.
            Assert.That(context.CompileGeneric<int>("en.Current").Evaluate(), Is.EqualTo(77));
            Assert.That(context.CompileGeneric<string>("redecl.ToString()").Evaluate(), Is.EqualTo("iface-to-string"));
            Assert.That(context.CompileGeneric<bool>("redecl.Equals(null)").Evaluate(), Is.True);
            Assert.That(context.CompileGeneric<string>("redecl.Prop").Evaluate(), Is.EqualTo("derived-prop"));
            Assert.That(context.CompileGeneric<string>("redecl.Method(1)").Evaluate(), Is.EqualTo("derived-method:1"));
            Assert.That(context.CompileGeneric<string>("redecl[5]").Evaluate(), Is.EqualTo("derived-indexer:5"));

            // Open generic method on derived interface does not hide callable base interface method.
            Assert.That(context.CompileGeneric<int>("genDerived.Read()").Evaluate(), Is.EqualTo(99));

            // Covariant unrelated interfaces remain ambiguous.
            ExpressionCompileException? variantProp = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("variant.Value"));
            Assert.That(variantProp?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));

            ExpressionCompileException? variantMethod = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("variant.Get()"));
            Assert.That(variantMethod?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));

            ExpressionCompileException? variantIndexer = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("variant[0]"));
            Assert.That(variantIndexer?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));

            ExpressionCompileException? ambig = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("conflict.Name"));
            Assert.That(ambig?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
        }
    }

    public interface IVariant<out T> { T Value { get; } T Get(); T this[int i] { get; } }
    public interface ICovariantConflict : IVariant<string>, IVariant<object> { }
    public sealed class CovariantConflictImpl : ICovariantConflict
    {
        string IVariant<string>.Value => "s";
        object IVariant<object>.Value => "o";
        string IVariant<string>.Get() => "s";
        object IVariant<object>.Get() => "o";
        string IVariant<string>.this[int i] => "s";
        object IVariant<object>.this[int i] => "o";
    }

    public interface IBaseRead { int Read(); }
    public interface IDerivedWithGeneric : IBaseRead { T Read<T>(); }
    public sealed class DerivedWithGenericImpl : IDerivedWithGeneric
    {
        public int Read() => 99;
        public T Read<T>() => default!;
    }

    [Test]
    public void QualifiedNamespaceAccessDoesNotFallBackToVariablesAtomsOrOnDemandFunctions()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(Math), "Math");
        context.Variables["x"] = 42;

        bool varResolverCalled = false;
        bool funcResolverCalled = false;
        context.Variables.ResolveVariableType += (_, args) =>
        {
            varResolverCalled = true;
            args.VariableType = typeof(int);
        };
        context.Variables.ResolveFunction += (_, args) =>
        {
            funcResolverCalled = true;
            args.ReturnType = typeof(int);
        };

        var engine = new Flee.CalcEngine.PublicTypes.CalculationEngine();
        engine.Add("atom", "10", new ExpressionContext());

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? varErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Math.x"));
            Assert.That(varErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));

            ExpressionCompileException? dynVarErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Math.missingVar"));
            Assert.That(dynVarErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            Assert.That(varResolverCalled, Is.False);

            ExpressionCompileException? funcErr = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("Math.foo()"));
            Assert.That(funcErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            Assert.That(funcResolverCalled, Is.False);

            ExpressionCompileException? atomErr = Assert.Throws<ExpressionCompileException>(() => engine.Add("other", "Math.atom", context));
            Assert.That(atomErr?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
        }
    }

    [Test]
    public void VirtualPropertyLookupRespectsCaseSensitivityAndValidatesMissingDescriptor()
    {
        var caseSensitive = new ExpressionContext();
        caseSensitive.Options.CaseSensitive = true;
        caseSensitive.Variables["s"] = "hello";
        caseSensitive.Variables["v"] = new VirtualPropertyBag(42);

        using (Assert.EnterMultipleScope())
        {
            ExpressionCompileException? wrongCase = Assert.Throws<ExpressionCompileException>(() => caseSensitive.CompileDynamic("s.length"));
            Assert.That(wrongCase?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            Assert.That(caseSensitive.CompileGeneric<int>("s.Length").Evaluate(), Is.EqualTo(5));

            ExpressionCompileException? wrongVirtualCase = Assert.Throws<ExpressionCompileException>(() => caseSensitive.CompileDynamic("v.dynamiccount"));
            Assert.That(wrongVirtualCase?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
            Assert.That(caseSensitive.CompileGeneric<int>("v.DynamicCount").Evaluate(), Is.EqualTo(42));

            ArgumentException? missingEx = Assert.Throws<ArgumentException>(() => caseSensitive.Variables.GetVirtualPropertyValueInternal<int>("length", "hello"));
            Assert.That(missingEx?.Message, Does.Contain("length").And.Contain("String"));
            Assert.That(caseSensitive.Variables.GetVirtualPropertyValueInternal<int>("Length", "hello"), Is.EqualTo(5));
            Assert.Throws<NullReferenceException>(() => caseSensitive.Variables.GetVirtualPropertyValueInternal<int>("Length", null!));
        }

        var caseInsensitive = new ExpressionContext();
        caseInsensitive.Options.CaseSensitive = false;
        var bag = new VirtualPropertyBag(7);
        caseInsensitive.Variables["v"] = bag;

        IGenericExpression<int> compiledVirtual = caseInsensitive.CompileGeneric<int>("v.dynamiccount");
        // Changing CaseSensitive on the template context after compilation must not break the already-compiled expression.
        caseInsensitive.Options.CaseSensitive = true;
        caseInsensitive.Variables["v"] = bag;
        Assert.That(compiledVirtual.Evaluate(), Is.EqualTo(7));

        // Removing the descriptor at runtime throws a property-specific ArgumentException.
        bag.ExposeProperty = false;
        ArgumentException? runtimeMissing = Assert.Throws<ArgumentException>(() => compiledVirtual.Evaluate());
        Assert.That(runtimeMissing?.Message, Does.Contain("dynamiccount").And.Contain(nameof(VirtualPropertyBag)));
    }

    [Test]
    public void DerivedNewFieldsAndPropertiesHideBaseMembersWithoutAmbiguity()
    {
        var derived = new DerivedShadowHolder();
        var context = new ExpressionContext(derived);
        context.Variables["d"] = derived;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.CompileGeneric<string>("d.Prop").Evaluate(), Is.EqualTo("derived-prop"));
            Assert.That(context.CompileGeneric<string>("d.Field").Evaluate(), Is.EqualTo("derived-field"));
            Assert.That(context.CompileGeneric<string>("Prop").Evaluate(), Is.EqualTo("derived-prop"));
            Assert.That(context.CompileGeneric<string>("Field").Evaluate(), Is.EqualTo("derived-field"));

            // Indexed property named Item on derived class does not hide parameterless Base.Item.
            Assert.That(context.CompileGeneric<string>("d.Item").Evaluate(), Is.EqualTo("base-item"));
            Assert.That(context.CompileGeneric<int>("d[2]").Evaluate(), Is.EqualTo(20));

            // Distinct names differing only by case remain ambiguous under CaseSensitive=false.
            ExpressionCompileException? caseConflict = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic("d.Mixed"));
            Assert.That(caseConflict?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
        }

        // Two separately imported types remain ambiguous even when one subclasses the other.
        var importCtx = new ExpressionContext();
        importCtx.Imports.AddType(typeof(BaseShadowHolder));
        importCtx.Imports.AddType(typeof(DerivedShadowHolder));
        ExpressionCompileException? importConflict = Assert.Throws<ExpressionCompileException>(() => importCtx.CompileDynamic("StaticVal"));
        Assert.That(importConflict?.Reason, Is.EqualTo(CompileExceptionReason.AmbiguousMatch));
    }

    public class BaseShadowHolder
    {
        public static int StaticVal => 1;
        public int Prop => 1;
        public int Field = 10;
        public int mixed => 2;
        public string Item => "base-item";
    }

    public class DerivedShadowHolder : BaseShadowHolder
    {
        public static new string StaticVal => "two";
        public new string Prop => "derived-prop";
        public new string Field = "derived-field";
        public string Mixed => "derived-mixed";
        public int this[int index] => index * 10;
    }

    [System.ComponentModel.TypeDescriptionProvider(typeof(VirtualPropertyBagProvider))]
    public sealed class VirtualPropertyBag : System.ComponentModel.CustomTypeDescriptor
    {
        public int Value { get; }
        public bool ExposeProperty { get; set; } = true;

        public VirtualPropertyBag(int value)
        {
            Value = value;
        }

        public override System.ComponentModel.PropertyDescriptorCollection GetProperties()
        {
            if (!ExposeProperty)
            {
                return System.ComponentModel.PropertyDescriptorCollection.Empty;
            }

            return new System.ComponentModel.PropertyDescriptorCollection(new System.ComponentModel.PropertyDescriptor[]
            {
                new DynamicCountDescriptor()
            });
        }
    }

    private sealed class VirtualPropertyBagProvider : System.ComponentModel.TypeDescriptionProvider
    {
        private static readonly System.ComponentModel.ICustomTypeDescriptor TypeDescriptorInstance = new StaticBagDescriptor();

        public override System.ComponentModel.ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance)
        {
            return instance as System.ComponentModel.ICustomTypeDescriptor ?? TypeDescriptorInstance;
        }

        private sealed class StaticBagDescriptor : System.ComponentModel.CustomTypeDescriptor
        {
            public override System.ComponentModel.PropertyDescriptorCollection GetProperties()
            {
                return new System.ComponentModel.PropertyDescriptorCollection(new System.ComponentModel.PropertyDescriptor[]
                {
                    new DynamicCountDescriptor()
                });
            }
        }
    }

    private sealed class DynamicCountDescriptor : System.ComponentModel.PropertyDescriptor
    {
        public DynamicCountDescriptor() : base("DynamicCount", null) { }
        public override Type ComponentType => typeof(VirtualPropertyBag);
        public override bool IsReadOnly => true;
        public override Type PropertyType => typeof(int);
        public override bool CanResetValue(object component) => false;
        public override object GetValue(object? component) => ((VirtualPropertyBag)component!).Value;
        public override void ResetValue(object component) => throw new NotSupportedException();
        public override void SetValue(object? component, object? value) => throw new NotSupportedException();
        public override bool ShouldSerializeValue(object component) => false;
    }

    public interface IBaseRedecl { object Prop { get; } object Method(int x); object this[int i] { get; } }
    public interface IRedeclaringInterface : IBaseRedecl
    {
        new string Prop { get; }
        new string Method(int x);
        new string this[int i] { get; }
        string ToString();
        bool Equals(object? obj);
    }
    public sealed class RedeclaringImpl : IRedeclaringInterface
    {
        object IBaseRedecl.Prop => "base-prop";
        object IBaseRedecl.Method(int x) => $"base-method:{x}";
        object IBaseRedecl.this[int i] => $"base-indexer:{i}";
        string IRedeclaringInterface.Prop => "derived-prop";
        string IRedeclaringInterface.Method(int x) => $"derived-method:{x}";
        string IRedeclaringInterface.this[int i] => $"derived-indexer:{i}";
        string IRedeclaringInterface.ToString() => "iface-to-string";
        bool IRedeclaringInterface.Equals(object? obj) => true;
        public override string ToString() => "object-to-string";
    }

    public interface IMyIntList : System.Collections.Generic.IList<int> { }
    public sealed class MyIntList : System.Collections.Generic.List<int>, IMyIntList { }

    public interface IDiamondBase { int Value { get; } }
    public interface IDiamondLeft : IDiamondBase { }
    public interface IDiamondRight : IDiamondBase { }
    public interface IDiamondInterface : IDiamondLeft, IDiamondRight { }
    public sealed class DiamondImpl : IDiamondInterface { public int Value => 123; }

    public interface IConflictA { string Name { get; } string this[int i] { get; } }
    public interface IConflictB { string Name { get; } string this[int i] { get; } }
    public interface IConflictingInterface : IConflictA, IConflictB { }
    public sealed class ConflictingImpl : IConflictingInterface
    {
        public string Name => "ok";
        public string this[int i] => "ok";
    }
}

public static class MemberHolderExtensions
{
    public static string Tag(this BindingTests.MemberHolder holder) => $"tagged:{holder.PI}";
}
