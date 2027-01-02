using System;
using System.Collections.Generic;
using System.Globalization;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture(false)]
[TestFixture(true)]
public class ExpressionDiagnosticTests(bool generic)
{
    private readonly ExpressionContext _context = new();

    [OneTimeSetUp]
    public void ConfigureCulture() => _context.Options.ParseCulture = CultureInfo.InvariantCulture;

    private ExpressionCompileException Reject(string source)
    {
        ExpressionCompileException error = Assert.Throws<ExpressionCompileException>(() =>
        {
            if (generic)
            {
                _context.CompileGeneric<int>(source);
            }
            else
            {
                _context.CompileDynamic(source);
            }
        })!;
        Assert.That(error.Line, Is.EqualTo(error.Diagnostics[0].Line));
        Assert.That(error.Column, Is.EqualTo(error.Diagnostics[0].Column));
        Assert.That(error.Reason, Is.EqualTo(error.Diagnostics[0].Reason));
        return error;
    }

    [TestCase("12 /", 1, 5, 4, 0)]
    [TestCase("", 1, 1, 0, 0)]
    [TestCase("12 /\n  )", 2, 3, 7, 1)]
    [TestCase("12 /\r\n  )", 2, 3, 8, 1)]
    [TestCase("12 /\r  )", 1, 8, 7, 1)]
    [TestCase("12 /\t)", 1, 6, 5, 1)]
    [TestCase("\"😀\" + )", 1, 8, 7, 1)]
    [TestCase("1 #abc\r\ndef#", 1, 3, 2, 10)]
    [TestCase("1 unexpected", 1, 3, 2, 10)]
    [TestCase("1 + \r\n\t", 2, 2, 7, 0)]
    public void Syntax(string source, int line, int column, int offset, int length)
    {
        ExpressionCompileException error = Reject(source);
        Assert.That(error.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        Assert.That(error.InnerException, Is.Not.Null);
        Assert.That(error.Message, Is.EqualTo($"SyntaxError: {error.InnerException!.Message}"));
        Assert.That(error.Diagnostics, Has.Count.EqualTo(1));
        ExpressionDiagnostic diagnostic = error.Diagnostics[0];
        Assert.That(diagnostic.Message, Is.Not.Empty);
        Assert.That(diagnostic.Message, Does.Not.Contain(", on line: "));
        Assert.That((diagnostic.Line, diagnostic.Column, diagnostic.Offset, diagnostic.Length),
            Is.EqualTo((line, column, offset, length)));
    }

    [Test]
    public void RecoveryAndReusePreserveSnapshot()
    {
        ExpressionCompileException error = Reject("1 + @2 + 3 + @4");
        IReadOnlyList<ExpressionDiagnostic> snapshot = error.Diagnostics;
        Assert.Throws<NotSupportedException>(() => ((IList<ExpressionDiagnostic>)snapshot).Clear());
        Assert.That(Reject("1 + @@").Diagnostics, Has.Count.EqualTo(1));
        Assert.That(_context.CompileDynamic("1 + 2").Evaluate(), Is.EqualTo(3));
        Assert.That(error.Diagnostics, Is.SameAs(snapshot));
        Assert.That(snapshot, Has.Count.EqualTo(2));
        Assert.That(error.Column, Is.EqualTo(5));
        for (int i = 0; i < 2; i++)
        {
            ExpressionDiagnostic d = snapshot[i];
            Assert.That(d.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
            Assert.That(d.Message, Is.EqualTo("unexpected character '@'"));
            Assert.That((d.Line, d.Column, d.Offset, d.Length),
                Is.EqualTo(i == 0 ? (1, 5, 4, 1) : (1, 14, 13, 1)));
        }
    }

    [Test]
    public void OffsetSurvivesBufferCompaction()
    {
        string prefix = new string(' ', 20000) + "1 +\n ";
        ExpressionDiagnostic diagnostic = Reject(prefix + "unknown").Diagnostics[0];
        Assert.That(diagnostic.Offset, Is.EqualTo(prefix.Length));
        Assert.That(diagnostic.Line, Is.EqualTo(2));
        Assert.That(diagnostic.Column, Is.EqualTo(2));
    }

    [TestCase("1 + #invalid#", CompileExceptionReason.InvalidFormat, 4, "#invalid#")]
    [TestCase("1 + unknown", CompileExceptionReason.UndefinedName, 4, "unknown")]
    [TestCase("\"a\".Length.Length", CompileExceptionReason.UndefinedName, 11, "Length")]
    [TestCase("\"a\".Missing(1)", CompileExceptionReason.UndefinedName, 4, "Missing")]
    [TestCase("unknown + unknown", CompileExceptionReason.UndefinedName, 0, "unknown")]
    [TestCase("1 + 2 + true", CompileExceptionReason.TypeMismatch, 6, "+")]
    [TestCase("1 + -true", CompileExceptionReason.TypeMismatch, 4, "-")]
    [TestCase("1 + 18446744073709551616U", CompileExceptionReason.ConstantOverflow, 4, "18446744073709551616U")]
    [TestCase("cast(true, int)", CompileExceptionReason.InvalidExplicitCast, 0, "cast")]
    [TestCase("if(1, 2, 3)", CompileExceptionReason.TypeMismatch, 0, "if")]
    [TestCase("1 in (true)", CompileExceptionReason.TypeMismatch, 2, "in")]
    public void Semantic(string source, CompileExceptionReason reason, int offset, string spelling)
    {
        ExpressionCompileException error = Reject(source);
        Assert.That(error.Reason, Is.EqualTo(reason));
        Assert.That(error.InnerException, Is.Null);
        Assert.That(error.Diagnostics, Has.Count.EqualTo(1));
        ExpressionDiagnostic d = error.Diagnostics[0];
        Assert.That(d.Message, Is.EqualTo(error.Message));
        Assert.That((d.Line, d.Column, d.Offset, d.Length), Is.EqualTo((1, offset + 1, offset, spelling.Length)));
        Assert.That(source.Substring(offset, spelling.Length), Is.EqualTo(spelling));
    }
}
