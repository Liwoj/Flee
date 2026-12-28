using System;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class MalformedParamArrayTests
{
    private static readonly Type Methods = CreateMethods();

    [TestCase("Scalar()")]
    [TestCase("Scalar(1, 2)")]
    [TestCase("receiver.ScalarExtension()")]
    [TestCase("receiver.ScalarExtension(1, 2)")]
    [TestCase("Matrix()")]
    [TestCase("Matrix(1)")]
    [TestCase("receiver.MatrixExtension(1)")]
    [TestCase("NonVector(1)")]
    [TestCase("receiver.NonVectorExtension()")]
    [TestCase("receiver.MatrixExtension(1, 2)")]
    public void InvalidExpansionReportsMissingOverload(string formula)
    {
        ExpressionContext context = CreateContext();
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error?.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [TestCase("Matrix(matrix)", 6)]
    [TestCase("receiver.MatrixExtension(matrix)", 6)]
    [TestCase("Scalar(7)", 7)]
    [TestCase("receiver.ScalarExtension(7)", 7)]
    [TestCase("Pick(7)", 7)]
    [TestCase("receiver.PickExtension(7)", 7)]
    [TestCase("Pick()", 0)]
    [TestCase("receiver.PickExtension()", 0)]
    [TestCase("Pick(7, 8)", 2)]
    [TestCase("receiver.PickExtension(7, 8)", 2)]
    [TestCase("Pick(values)", 3)]
    [TestCase("receiver.PickExtension(values)", 3)]
    public void DirectCallsAndValidParamsOverloadsStillBind(string formula, int expected)
    {
        Assert.That(CreateContext().CompileGeneric<int>(formula).Evaluate(), Is.EqualTo(expected));
    }

    private static ExpressionContext CreateContext()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(Methods);
        context.Variables["matrix"] = new int[2, 3];
        context.Variables["receiver"] = "test";
        context.Variables["values"] = new[] { 1, 2, 3 };
        return context;
    }

    private static Type CreateMethods()
    {
        var name = new AssemblyName("MalformedParamArrays");
#if NETFRAMEWORK
        AssemblyBuilder assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#else
        var assembly = AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run);
#endif
        TypeBuilder builder = assembly.DefineDynamicModule("M").DefineType("Methods", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        foreach (bool extension in new[] { false, true })
        {
            DefineMethod(builder, "Scalar", typeof(int), extension);
            DefineMethod(builder, "Matrix", typeof(int[,]), extension);
            DefineMethod(builder, "NonVector", typeof(int).MakeArrayType(1), extension);
            DefineMethod(builder, "Pick", typeof(int), extension);
            DefineMethod(builder, "Pick", typeof(int[,]), extension);
            DefineMethod(builder, "Pick", typeof(int[]), extension);
        }

        return builder.CreateType()!;
    }

    private static void DefineMethod(TypeBuilder builder, string name, Type parameter, bool extension)
    {
        Type[] parameters = extension ? new[] { typeof(string), parameter } : new[] { parameter };
        MethodBuilder method = builder.DefineMethod(
            extension ? name + "Extension" : name,
            MethodAttributes.Public | MethodAttributes.Static,
            typeof(int),
            parameters);
        if (extension)
        {
            method.SetCustomAttribute(new CustomAttributeBuilder(typeof(ExtensionAttribute).GetConstructor(Type.EmptyTypes)!, Array.Empty<object>()));
        }

        // C# rejects ParamArrayAttribute on scalar and multidimensional parameters.
        method.DefineParameter(parameters.Length, ParameterAttributes.None, "args")
            .SetCustomAttribute(new CustomAttributeBuilder(typeof(ParamArrayAttribute).GetConstructor(Type.EmptyTypes)!, Array.Empty<object>()));

        ILGenerator il = method.GetILGenerator();
        il.Emit(extension ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0);
        if (parameter.IsArray)
        {
            il.Emit(OpCodes.Callvirt, typeof(Array).GetProperty(nameof(Array.Length))!.GetGetMethod()!);
        }

        il.Emit(OpCodes.Ret);
    }
}
