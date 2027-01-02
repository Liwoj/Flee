namespace Flee.Parsing;

internal readonly struct SourceSpan(int line, int column, int offset, int length)
{
    internal int Line { get; } = line;
    internal int Column { get; } = column;
    internal int Offset { get; } = offset;
    internal int Length { get; } = length;
}
