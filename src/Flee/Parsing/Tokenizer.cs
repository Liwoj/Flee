// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Tokenizer.cs
 *
 * This library is free software; you can redistribute it and/or
 * modify it under the terms of the GNU Lesser General Public License
 * as published by the Free Software Foundation; either version 3
 * of the License, or (at your option) any later version.
 *
 * This library is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
 * Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public
 * License along with this library; if not, write to the Free
 * Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
 * MA 02111-1307, USA.
 *
 * Copyright (c) 2003-2009 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using System.Text;
using System.Text.RegularExpressions;

namespace Flee.Parsing;

/// <summary>
/// Groups characters into tokens by comparing literal and regular expression matches at the current input
/// position.
/// </summary>
internal class Tokenizer
{
    private readonly StringDFAMatcher _stringDfaMatcher;
    private readonly NFAMatcher _nfaMatcher;
    private readonly RegExpMatcher _regExpMatcher;
    private ReaderBuffer _buffer;
    private readonly TokenMatch _lastMatch = new TokenMatch();

    internal int Offset { get; private set; }

    public Tokenizer(TextReader input)
        : this(input, false)
    {
    }

    public Tokenizer(TextReader input, bool ignoreCase)
    {
        _stringDfaMatcher = new StringDFAMatcher(ignoreCase);
        _nfaMatcher = new NFAMatcher(ignoreCase);
        _regExpMatcher = new RegExpMatcher(ignoreCase);
        _buffer = new ReaderBuffer(input);
    }

    public string? GetPatternDescription(int id)
    {
        TokenPattern? pattern = _stringDfaMatcher.GetPattern(id);
        if (pattern == null)
        {
            pattern = _nfaMatcher.GetPattern(id);
        }

        if (pattern == null)
        {
            pattern = _regExpMatcher.GetPattern(id);
        }

        return pattern?.ToShortString();
    }

    public int GetCurrentLine()
    {
        return _buffer.LineNumber;
    }

    public int GetCurrentColumn()
    {
        return _buffer.ColumnNumber;
    }

    /// <summary>
    /// Registers a literal with the string automaton or compiles a regular expression using the available
    /// engines.
    /// </summary>
    /// <param name="pattern">The token definition, including its ID and matching text.</param>
    /// <param name="nfa">Try the NFA before the other regular expression engines.</param>
    /// <exception cref="ParserCreationException">The pattern type is unknown or compilation failed.</exception>
    public void AddPattern(TokenPattern pattern, bool nfa = true)
    {
        switch (pattern.Type)
        {
            case TokenPattern.PatternType.STRING:
                try
                {
                    _stringDfaMatcher.AddPattern(pattern);
                }
                catch (Exception e)
                {
                    throw new ParserCreationException(
                        ParserCreationException.ErrorType.INVALID_TOKEN,
                        pattern.Name,
                        "error adding string token: " +
                        e.Message);
                }

                break;
            case TokenPattern.PatternType.REGEXP:
                if (nfa)
                {
                    try
                    {
                        _nfaMatcher.AddPattern(pattern);
                    }
                    catch (Exception)
                    {
                        nfa = false;
                    }
                }

                if (!nfa)
                {
                    try
                    {
                        _regExpMatcher.AddPattern(pattern);
                    }
                    catch (Exception e)
                    {
                        throw new ParserCreationException(
                            ParserCreationException.ErrorType.INVALID_TOKEN,
                            pattern.Name,
                            "regular expression contains error(s): " +
                            e.Message);
                    }
                }

                break;
            default:
                throw new ParserCreationException(
                    ParserCreationException.ErrorType.INVALID_TOKEN,
                    pattern.Name,
                    "pattern type " + pattern.Type +
                    " is undefined");
        }
    }

    /// <summary>
    /// Replaces the input buffer and clears the previous match while preserving all registered patterns.
    /// </summary>
    public void Reset(TextReader input)
    {
        //this.buffer.Dispose();
        _buffer = new ReaderBuffer(input);
        _lastMatch.Clear();
        Offset = 0;
    }

    /// <summary>Consumes ignored tokens and returns the next visible token.</summary>
    /// <returns>The next token, or <see langword="null"/> at end of input.</returns>
    /// <exception cref="ParseException">Reading failed or an unmatched character was consumed.</exception>
    public Token? Next()
    {
        Token? token = null;

        do
        {
            token = NextToken();
            if (token == null)
            {
                return null;
            }

            if (token.Pattern.Ignore)
            {
                token = null;
            }
        } while (token == null);

        return token;
    }

    /// <summary>
    /// Tries the literal DFA, the NFA and then the remaining expressions. Only a longer match replaces the
    /// current candidate, so the first match wins ties. An unmatched character is consumed before reporting
    /// its position.
    /// </summary>
    private Token? NextToken()
    {
        try
        {
            _lastMatch.Clear();
            _stringDfaMatcher.Match(_buffer, _lastMatch);
            _nfaMatcher.Match(_buffer, _lastMatch);
            _regExpMatcher.Match(_buffer, _lastMatch);
            int line;
            int column;
            if (_lastMatch.Length > 0)
            {
                line = _buffer.LineNumber;
                column = _buffer.ColumnNumber;
                // A positive match records both the pattern and buffered input.
                string str = _buffer.Read(_lastMatch.Length)!;
                Token token = NewToken(
                    _lastMatch.Pattern!,
                    str,
                    line,
                    column);
                token.Offset = Offset;
                Offset += str.Length;
                return token;
            }
            else if (_buffer.Peek(0) < 0)
            {
                return null;
            }
            else
            {
                line = _buffer.LineNumber;
                column = _buffer.ColumnNumber;
                string character = _buffer.Read(1)!; // Peek above ruled out EOF.
                int start = Offset;
                Offset += character.Length;
                throw new ParseException(
                    ParseException.ErrorType.UNEXPECTED_CHAR,
                    character,
                    line,
                    column)
                { Offset = start, Length = character.Length };
            }
        }
        catch (IOException e)
        {
            throw new ParseException(
                ParseException.ErrorType.IO,
                e.Message,
                -1,
                -1);
        }
    }

    protected virtual Token NewToken(
        TokenPattern pattern,
        string image,
        int line,
        int column)
    {
        return new Token(
            pattern,
            image,
            line,
            column);
    }

    public override string ToString()
    {
        var buffer = new StringBuilder();
        buffer.Append(_stringDfaMatcher);
        buffer.Append(_nfaMatcher);
        buffer.Append(_regExpMatcher);
        return buffer.ToString();
    }
}

/// <summary>Groups token patterns handled by a single matching strategy.</summary>
internal abstract class TokenMatcher
{
    protected TokenPattern[] Patterns = Array.Empty<TokenPattern>();

    protected bool IgnoreCase = false;

    protected TokenMatcher(bool ignoreCase)
    {
        IgnoreCase = ignoreCase;
    }

    public abstract void Match(ReaderBuffer buffer, TokenMatch match);

    public TokenPattern? GetPattern(int id)
    {
        for (int i = 0; i < Patterns.Length; i++)
        {
            if (Patterns[i].Id == id)
            {
                return Patterns[i];
            }
        }

        return null;
    }

    public virtual void AddPattern(TokenPattern pattern)
    {
        Array.Resize(ref Patterns, Patterns.Length + 1);
        Patterns[Patterns.Length - 1] = pattern;
    }

    public override string ToString()
    {
        var buffer = new StringBuilder();

        for (int i = 0; i < Patterns.Length; i++)
        {
            buffer.Append(Patterns[i]);
            buffer.Append("\n\n");
        }

        return buffer.ToString();
    }
}

/// <summary>Tests all literal patterns in a single traversal of their shared prefixes.</summary>
internal class StringDFAMatcher : TokenMatcher
{
    private readonly TokenStringDFA _automaton = new TokenStringDFA();

    public StringDFAMatcher(bool ignoreCase)
        : base(ignoreCase)
    {
    }

    public override void AddPattern(TokenPattern pattern)
    {
        _automaton.AddMatch(pattern.Pattern, IgnoreCase, pattern);
        base.AddPattern(pattern);
    }

    public override void Match(ReaderBuffer buffer, TokenMatch match)
    {
        TokenPattern? res = _automaton.Match(buffer, IgnoreCase);

        if (res != null)
        {
            match.Update(res.Pattern.Length, res);
        }
    }
}

/// <summary>Matches the regular expressions compiled into the shared nondeterministic automaton.</summary>
internal class NFAMatcher : TokenMatcher
{
    private readonly TokenNFA _automaton = new TokenNFA();

    public NFAMatcher(bool ignoreCase)
        : base(ignoreCase)
    {
    }

    public override void AddPattern(TokenPattern pattern)
    {
        _automaton.AddRegExpMatch(pattern.Pattern, IgnoreCase, pattern);

        base.AddPattern(pattern);
    }

    public override void Match(ReaderBuffer buffer, TokenMatch match)
    {
        _automaton.Match(buffer, match);
    }
}

/// <summary>
/// Tries each remaining expression in registration order. Compilation first uses Grammatica and falls back to
/// the .NET engine if construction fails.
/// </summary>
internal class RegExpMatcher : TokenMatcher
{
    private REHandler[] _regExps = Array.Empty<REHandler>();

    public RegExpMatcher(bool ignoreCase)
        : base(ignoreCase)
    {
    }

    public override void AddPattern(TokenPattern pattern)
    {
        REHandler re;
        try
        {
            re = new GrammaticaRE(pattern.Pattern, IgnoreCase);
            pattern.DebugInfo = "Grammatica regexp\n" + re;
        }
        catch (Exception)
        {
            re = new SystemRE(pattern.Pattern, IgnoreCase);
            pattern.DebugInfo = "native .NET regexp";
        }

        Array.Resize(ref _regExps, _regExps.Length + 1);
        _regExps[_regExps.Length - 1] = re;
        base.AddPattern(pattern);
    }

    public override void Match(ReaderBuffer buffer, TokenMatch match)
    {
        for (int i = 0; i < _regExps.Length; i++)
        {
            int length = _regExps[i].Match(buffer);
            if (length > 0)
            {
                match.Update(length, Patterns[i]);
            }
        }
    }
}

/// <summary>Tests one expression at the current input position without consuming characters.</summary>
internal abstract class REHandler
{
    public abstract int Match(ReaderBuffer buffer);
}

/// <summary>Reuses a Grammatica matcher by resetting it to the current buffer before subsequent attempts.</summary>
internal class GrammaticaRE : REHandler
{
    private readonly RegExp _regExp;
    private Matcher? _matcher = null;

    public GrammaticaRE(string regex, bool ignoreCase)
    {
        _regExp = new RegExp(regex, ignoreCase);
    }

    public override int Match(ReaderBuffer buffer)
    {
        if (_matcher == null)
        {
            _matcher = _regExp.Matcher(buffer);
        }
        else
        {
            _matcher.Reset(buffer);
        }

        return _matcher.MatchFromBeginning() ? _matcher.Length() : 0;
    }
}

/// <summary>
/// Runs a .NET regular expression over a buffered snapshot. A match starting after the current position is
/// discarded.
/// </summary>
internal class SystemRE : REHandler
{
    private readonly Regex _reg;

    public SystemRE(string regex, bool ignoreCase)
    {
        if (ignoreCase)
        {
            _reg = new Regex(regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        else
        {
            _reg = new Regex(regex);
        }
    }

    /// <summary>
    /// Requests a look-ahead offset of 16,384 characters before taking the snapshot. The snapshot can end
    /// before the underlying input does.
    /// </summary>
    public override int Match(ReaderBuffer buffer)
    {
        if (buffer.Peek(0) < 0)
        {
            return 0;
        }

        Match m;

        // Ugly hack since .NET doesn't have a flag for when the
        // end of the input string was encountered...
        buffer.Peek(1024 * 16);
        // Also, there is no API to limit the search to the specified
        // position, so we double-check the index afterwards instead.
        m = _reg.Match(buffer.ToString(), buffer.Position);
        if (m.Success && m.Index == buffer.Position)
        {
            return m.Length;
        }
        else
        {
            return 0;
        }
    }
}
