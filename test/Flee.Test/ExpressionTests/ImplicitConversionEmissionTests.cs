using System;
using System.Reflection;
using System.Reflection.Emit;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ImplicitConversionEmissionTests
{
    private static Type InternalType(string name) =>
        typeof(ExpressionContext).Assembly.GetType("Flee." + name, throwOnError: true)!;

    private static object CreateGenerator()
    {
        var method = new DynamicMethod("InvalidConversion", typeof(void), Type.EmptyTypes);
        return Activator.CreateInstance(InternalType("InternalTypes.FleeILGenerator"), method.GetILGenerator())!;
    }

    private static object CreateLiteral() =>
        Activator.CreateInstance(InternalType("ExpressionElements.Literals.Integral.Int32LiteralElement"), 1)!;

    // Binding rejects int-to-bool conversions. Invoke the emitters directly to simulate
    // a disagreement between binding and emission without changing the public API.
    [Test]
    public void EmitChildWithConvert_ImpossibleBoundConversion_StopsEmission()
    {
        Type binary = InternalType("ExpressionElements.Base.BinaryExpressionElement");
        MethodInfo emit = binary.GetMethod("EmitChildWithConvert", BindingFlags.NonPublic | BindingFlags.Static)!;
        object?[] arguments = [CreateLiteral(), typeof(bool), CreateGenerator(), null];

        AssertConversionFailure(() => emit.Invoke(null, arguments), "binary operand");
    }

    [TestCase(typeof(Action<bool>), "method argument")]
    [TestCase(typeof(Action<bool, bool>), "extension method receiver")]
    [TestCase(typeof(Action<int, bool>), "extension method argument")]
    public void EmitCall_ImpossibleBoundConversion_StopsEmission(Type signature, string site)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        const string members = "ExpressionElements.MemberElements.";
        Type callType = InternalType(members + "FunctionCallElement");
        object literal = CreateLiteral();
        var elements = Array.CreateInstance(literal.GetType(), 1);
        elements.SetValue(literal, 0);
        object? list = Activator.CreateInstance(InternalType(members + "ArgumentList"), elements);
        object call = Activator.CreateInstance(callType, "Test", list)!;
        ParameterInfo[] parameters = signature.GetMethod("Invoke")!.GetParameters();
        string emitter = "EmitRegularFunctionInternal";
        if (parameters.Length == 2)
        {
            // The first parameter represents the receiver. An int receiver lets us reach the argument guard.
            object? receiver = Activator.CreateInstance(InternalType(members + "ExpressionMemberElement"), literal);
            callType.GetField("Previous", flags)!.SetValue(call, receiver);
            emitter = "EmitExtensionFunctionInternal";
        }

        MethodInfo emit = callType.GetMethod(emitter, flags)!;
        object?[] arguments = [parameters, elements, CreateGenerator(), null];
        AssertConversionFailure(() => emit.Invoke(call, arguments), site);
    }

    private static void AssertConversionFailure(Action emit, string site)
    {
        TargetInvocationException error = Assert.Throws<TargetInvocationException>(emit)!;

        Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        Assert.That(error.InnerException!.Message, Does.Contain("System.Int32")
            .And.Contain("System.Boolean")
            .And.Contain("for " + site));
    }
}
