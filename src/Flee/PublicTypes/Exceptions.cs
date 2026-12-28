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
    private readonly CompileExceptionReason _myReason;

    internal ExpressionCompileException(string message, CompileExceptionReason reason)
        : base(message)
    {
        _myReason = reason;
    }

    internal ExpressionCompileException(ParserLogException parseException)
        : base(string.Empty, parseException)
    {
        _myReason = CompileExceptionReason.SyntaxError;
    }

    // Preserve Reason for existing serializers. Marking the override obsolete would add warnings for VB callers.
#pragma warning disable SYSLIB0051, CS0672
    private ExpressionCompileException(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context)
        : base(info, context)
    {
        _myReason = (CompileExceptionReason)info.GetInt32("Reason");
    }

    /// <summary>Stores the exception data, including <see cref="Reason"/>, for serialization.</summary>
    /// <param name="info">The destination for the exception data.</param>
    /// <param name="context">The serialization context.</param>
    public override void GetObjectData(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context)
    {
        base.GetObjectData(info, context);
        info.AddValue("Reason", Convert.ToInt32(_myReason));
    }
#pragma warning restore SYSLIB0051, CS0672

    /// <summary>Gets the compilation error description, including parser details for syntax errors.</summary>
    public override string Message
    {
        get
        {
            if (_myReason == CompileExceptionReason.SyntaxError)
            {
                // Deserialization can restore SyntaxError without an inner exception.
                Exception? innerEx = InnerException;
                string msg =
                    $"{Utility.GetCompileErrorMessage(CompileErrorResourceKeys.SyntaxError)}: {innerEx.Message}";
                return msg;
            }
            else
            {
                return base.Message;
            }
        }
    }

    /// <summary>Gets the category of the compilation error.</summary>
    public CompileExceptionReason Reason => _myReason;
}
