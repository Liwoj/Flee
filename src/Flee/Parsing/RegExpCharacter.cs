namespace Flee.Parsing;

internal static class RegExpCharacter
{
    internal static bool MatchesDot(char c) => c is not ('\n' or '\r' or '\u0085' or '\u2028' or '\u2029');

    internal static bool IsDigit(char c) => c is >= '0' and <= '9';

    internal static bool IsWhitespace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r' or '\v';

    internal static bool IsWord(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_' || IsDigit(c);
}
