namespace Flee.PublicTypes;

/// <summary>Describes one compilation error in the original expression.</summary>
/// <remarks>
/// Positions count UTF-16 code units. A tab or standalone carriage return counts as one column.
/// A line feed starts a new line, including in a CRLF pair.
/// </remarks>
public sealed class ExpressionDiagnostic
{
    internal ExpressionDiagnostic(CompileExceptionReason reason, string message,
        int? line = null, int? column = null, int? offset = null, int? length = null)
    {
        Reason = reason;
        Message = message;
        Line = line;
        Column = column;
        Offset = offset;
        Length = length;
    }

    /// <summary>Gets the category of this error.</summary>
    public CompileExceptionReason Reason { get; }

    /// <summary>Gets the description without any coordinates appended by the parser.</summary>
    public string Message { get; }

    /// <summary>Gets the one-based starting line, or null if unknown.</summary>
    public int? Line { get; }

    /// <summary>Gets the one-based starting column, or null if unknown.</summary>
    public int? Column { get; }

    /// <summary>Gets the zero-based UTF-16 offset, or null if unknown.</summary>
    public int? Offset { get; }

    /// <summary>Gets the UTF-16 length, zero at end of input, or null if unknown.</summary>
    public int? Length { get; }
}
