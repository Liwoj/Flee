// Original Flee notice from Lib/PublicTypes/Exceptions.vb
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public License
// as published by the Free Software Foundation; either version 2.1
// of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free
// Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
// MA 02111-1307, USA.
//
// Flee - Fast Lightweight Expression Evaluator
// Copyright © 2007 Eugene Ciloci

// C# port in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using Flee.InternalTypes;
using Flee.Parsing;
using Flee.Resources;

namespace Flee.PublicTypes;

/// <summary>Identifies the cause of an <see cref="ExpressionCompileException"/>.</summary>
public enum CompileExceptionReason
{
    /// <summary>The parser could not recognize the expression.</summary>
    SyntaxError,

    /// <summary>A constant is outside the range of its type.</summary>
    ConstantOverflow,

    /// <summary>An operand, argument or result has an incompatible type.</summary>
    TypeMismatch,

    /// <summary>A name or matching overload could not be resolved.</summary>
    UndefinedName,

    /// <summary>The selected method returns void.</summary>
    FunctionHasNoReturnValue,

    /// <summary>The requested explicit conversion is invalid.</summary>
    InvalidExplicitCast,

    /// <summary>More than one candidate matches the reference.</summary>
    AmbiguousMatch,

    /// <summary>The matching member is inaccessible to the expression.</summary>
    AccessDenied,

    /// <summary>A literal, such as a date or time interval, has an invalid format.</summary>
    InvalidFormat
}

/// <summary>Reports an error encountered while compiling an expression.</summary>
[Serializable()]
public sealed class ExpressionCompileException : Exception
{
    private readonly CompileExceptionReason _reason;
    private IReadOnlyList<ExpressionDiagnostic> _diagnostics;

    internal ExpressionCompileException(string message, CompileExceptionReason reason, SourceSpan? span = null)
        : base(message)
    {
        _reason = reason;
        _diagnostics = SingleDiagnostic(message, span);
    }

    internal ExpressionCompileException(ParserLogException parseException)
        : base(string.Empty, parseException)
    {
        _reason = CompileExceptionReason.SyntaxError;
        _diagnostics = ParserDiagnostics(parseException);
    }

    private IReadOnlyList<ExpressionDiagnostic> SingleDiagnostic(string message, SourceSpan? span) =>
        Array.AsReadOnly(new[] { new ExpressionDiagnostic(Reason, message, span?.Line, span?.Column, span?.Offset, span?.Length) });

    internal void SetSourceSpan(SourceSpan span)
    {
        _diagnostics = SingleDiagnostic(Message, span);
    }

    private static IReadOnlyList<ExpressionDiagnostic> ParserDiagnostics(ParserLogException log)
    {
        var errors = new ExpressionDiagnostic[log.Count];
        for (int i = 0; i < errors.Length; i++)
        {
            ParseException error = log[i];
            errors[i] = new ExpressionDiagnostic(CompileExceptionReason.SyntaxError, error.ErrorMessage,
                error.Line > 0 ? error.Line : null, error.Column > 0 ? error.Column : null, error.Offset, error.Length);
        }

        return Array.AsReadOnly(errors);
    }

    // Preserve Reason for existing serializers. Marking the override obsolete would add warnings for VB callers.
#pragma warning disable SYSLIB0051, CS0672
    private ExpressionCompileException(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context)
        : base(info, context)
    {
        _reason = (CompileExceptionReason)info.GetInt32("Reason");
        _diagnostics = InnerException is ParserLogException log && _reason == CompileExceptionReason.SyntaxError
            ? ParserDiagnostics(log)
            : SingleDiagnostic(Message, null);
    }

    /// <summary>Stores the exception data, including <see cref="Reason"/>, for serialization.</summary>
    /// <param name="info">The destination for the exception data.</param>
    /// <param name="context">The serialization context.</param>
    public override void GetObjectData(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context)
    {
        base.GetObjectData(info, context);
        info.AddValue("Reason", Convert.ToInt32(_reason));
    }
#pragma warning restore SYSLIB0051, CS0672

    /// <summary>Gets the compilation error description, including parser details for syntax errors.</summary>
    public override string Message
    {
        get
        {
            // Deserialization can restore SyntaxError without an inner exception.
            if (_reason == CompileExceptionReason.SyntaxError && InnerException is Exception innerEx)
            {
                return $"{Utility.GetCompileErrorMessage(CompileErrorResourceKeys.SyntaxError)}: {innerEx.Message}";
            }

            return base.Message;
        }
    }

    /// <summary>Gets an immutable snapshot of the errors in reporting order.</summary>
    public IReadOnlyList<ExpressionDiagnostic> Diagnostics => _diagnostics;

    /// <summary>Gets the first diagnostic's one-based line, or null if unknown.</summary>
    public int? Line => Diagnostics.Count == 0 ? null : Diagnostics[0].Line;

    /// <summary>Gets the first diagnostic's one-based column, or null if unknown.</summary>
    public int? Column => Diagnostics.Count == 0 ? null : Diagnostics[0].Column;

    /// <summary>Gets the category of the compilation error.</summary>
    public CompileExceptionReason Reason => _reason;
}
