using System;
using System.Reflection;
using System.Runtime.Serialization;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ExpressionCompileExceptionTests
{
    [Test]
    public void Message_DeserializedSyntaxErrorWithoutInnerException_ReturnsStoredMessage()
    {
        SerializationInfo info = Serialize(new Exception("Stored diagnostic"));
        info.AddValue("Reason", (int)CompileExceptionReason.SyntaxError);

        ExpressionCompileException error = Deserialize(info);

        Assert.That(error.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        Assert.That(error.InnerException, Is.Null);
        Assert.That(error.Message, Is.EqualTo("Stored diagnostic"));
        Assert.That(error.Line, Is.Null);
        Assert.That(error.Column, Is.Null);
        Assert.That(error.Diagnostics, Has.Count.EqualTo(1));
        Assert.That(error.Diagnostics[0].Message, Is.EqualTo(error.Message));
        Assert.That(error.Diagnostics[0].Offset, Is.Null);
        Assert.That(error.Diagnostics[0].Length, Is.Null);
    }

    [Test]
    public void Message_ParserError_PreservesParserDetailsAcrossRoundTrip()
    {
        var context = new ExpressionContext();
        ExpressionCompileException error = Assert.Throws<ExpressionCompileException>(
            () => context.CompileGeneric<int>("12 /"))!;
        Assert.That(error.InnerException, Is.Not.Null);
        string expected = $"SyntaxError: {error.InnerException!.Message}";
        Assert.That(error.Message, Is.EqualTo(expected));

        ExpressionCompileException restored = Deserialize(Serialize(error));

        Assert.That(restored.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        Assert.That(restored.InnerException, Is.SameAs(error.InnerException));
        Assert.That(restored.Message, Is.EqualTo(expected));
    }

    [TestCase(CompileExceptionReason.ConstantOverflow)]
    [TestCase(CompileExceptionReason.TypeMismatch)]
    [TestCase(CompileExceptionReason.UndefinedName)]
    [TestCase(CompileExceptionReason.FunctionHasNoReturnValue)]
    [TestCase(CompileExceptionReason.InvalidExplicitCast)]
    [TestCase(CompileExceptionReason.AmbiguousMatch)]
    [TestCase(CompileExceptionReason.AccessDenied)]
    [TestCase(CompileExceptionReason.InvalidFormat)]
    public void Message_NonSyntaxError_PreservesStoredMessageAcrossRoundTrip(CompileExceptionReason reason)
    {
        var inner = new Exception("Inner diagnostic");
        SerializationInfo info = Serialize(new Exception("Stored diagnostic", inner));
        info.AddValue("Reason", (int)reason);

        ExpressionCompileException restored = Deserialize(Serialize(Deserialize(info)));

        Assert.That(restored.Reason, Is.EqualTo(reason));
        Assert.That(restored.InnerException, Is.SameAs(inner));
        Assert.That(restored.Message, Is.EqualTo("Stored diagnostic"));
    }

    [Test]
    public void GenericMismatchCoversOriginalExpression()
    {
        const string Source = " \n true ";
        var context = new ExpressionContext();
        ExpressionCompileException error = Assert.Throws<ExpressionCompileException>(() => context.CompileGeneric<int>(Source))!;
        Assert.That(error.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
        ExpressionDiagnostic d = error.Diagnostics[0];
        Assert.That((d.Line, d.Column, d.Offset, d.Length), Is.EqualTo((1, 1, 0, Source.Length)));
    }

    private static SerializationInfo Serialize(Exception error)
    {
        // Exercise the existing exception contract entirely in memory.
#pragma warning disable SYSLIB0050, SYSLIB0051
        var info = new SerializationInfo(typeof(ExpressionCompileException), new FormatterConverter());
        error.GetObjectData(info, default);
#pragma warning restore SYSLIB0050, SYSLIB0051

        return info;
    }

    private static ExpressionCompileException Deserialize(SerializationInfo info)
    {
        ConstructorInfo constructor = typeof(ExpressionCompileException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(SerializationInfo), typeof(StreamingContext)],
            modifiers: null)!;

        return (ExpressionCompileException)constructor.Invoke([info, default(StreamingContext)]);
    }
}
