// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * RegExp.cs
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

using System.Globalization;
using System.Text;

namespace Flee.Parsing;

/// <summary>
/// Compiles a Grammatica regular expression into an element tree. Separate matchers can share the compiled
/// expression while keeping their own backtracking state.
/// </summary>
internal class RegExp
{
    private readonly Element _element;
    private readonly string _pattern;
    private readonly bool _ignoreCase;
    private int _pos;

    public RegExp(string pattern)
        : this(pattern, false)
    {
    }

    /// <summary>Parses the complete expression using Grammatica syntax.</summary>
    /// <param name="pattern">The expression to compile.</param>
    /// <param name="ignoreCase">Whether to fold case using invariant character mappings.</param>
    /// <exception cref="RegExpException">The pattern contains invalid or unsupported syntax.</exception>
    public RegExp(string pattern, bool ignoreCase)
    {
        _pattern = pattern;
        _ignoreCase = ignoreCase;
        _pos = 0;
        _element = ParseExpr();
        if (_pos < pattern.Length)
        {
            throw new RegExpException(
                RegExpException.ErrorType.UNEXPECTED_CHARACTER,
                _pos,
                pattern);
        }
    }

    public Matcher Matcher(string str)
    {
        return Matcher(new ReaderBuffer(new StringReader(str)));
    }

    /// <summary>
    /// Clones the element tree for an independent matcher. The supplied input buffer remains shared with its
    /// caller.
    /// </summary>
    public Matcher Matcher(ReaderBuffer buffer)
    {
        return new Matcher((Element)_element.Clone(), buffer, _ignoreCase);
    }

    public override string ToString()
    {
        var str = new StringWriter();
        str.WriteLine("Regular Expression");
        str.WriteLine("  Pattern: " + _pattern);
        str.Write("  Flags:");
        if (_ignoreCase)
        {
            str.Write(" caseignore");
        }

        str.WriteLine();
        str.WriteLine("  Compiled:");
        _element.PrintTo(str, "    ");
        return str.ToString();
    }

    /// <summary>
    /// Parses alternatives separated by a vertical bar. Concatenation binds more tightly than alternation.
    /// </summary>
    private Element ParseExpr()
    {
        Element first = ParseTerm();
        if (PeekChar(0) != '|')
        {
            return first;
        }
        else
        {
            ReadChar('|');
            Element second = ParseExpr();
            return new AlternativeElement(first, second);
        }
    }

    private Element ParseTerm()
    {
        var list = new List<Element>();

        list.Add(ParseFact());
        while (true)
        {
            switch (PeekChar(0))
            {
                case -1:
                case ')':
                case ']':
                case '{':
                case '}':
                case '?':
                case '+':
                case '|':
                    return CombineElements(list);
                default:
                    list.Add(ParseFact());
                    break;
            }
        }
    }

    /// <summary>
    /// Applies an optional repetition modifier to one atom, which may itself be a parenthesized expression.
    /// </summary>
    private Element ParseFact()
    {
        Element elem = ParseAtom();
        switch (PeekChar(0))
        {
            case '?':
            case '*':
            case '+':
            case '{':
                return ParseAtomModifier(elem);
            default:
                return elem;
        }
    }

    private Element ParseAtom()
    {
        Element elem;

        switch (PeekChar(0))
        {
            case '.':
                ReadChar('.');
                return CharacterSetElement.Dot;
            case '(':
                ReadChar('(');
                elem = ParseExpr();
                ReadChar(')');
                return elem;
            case '[':
                ReadChar('[');
                elem = ParseCharSet();
                ReadChar(']');
                return elem;
            case -1:
            case ')':
            case ']':
            case '{':
            case '}':
            case '?':
            case '*':
            case '+':
            case '|':
                throw new RegExpException(
                    RegExpException.ErrorType.UNEXPECTED_CHARACTER,
                    _pos,
                    _pattern);
            default:
                return ParseChar();
        }
    }

    /// <summary>
    /// Parses the repetition bounds and an optional suffix. A question mark requests reluctant matching and a
    /// plus sign requests possessive matching.
    /// </summary>
    private Element ParseAtomModifier(Element elem)
    {
        int min = 0;
        int max = -1;
        RepeatElement.RepeatType type;
        int firstPos;

        // Read min and max
        type = RepeatElement.RepeatType.GREEDY;
        switch (ReadChar())
        {
            case '?':
                min = 0;
                max = 1;
                break;
            case '*':
                min = 0;
                max = -1;
                break;
            case '+':
                min = 1;
                max = -1;
                break;
            case '{':
                firstPos = _pos - 1;
                min = ReadNumber();
                max = min;
                if (PeekChar(0) == ',')
                {
                    ReadChar(',');
                    max = -1;
                    if (PeekChar(0) != '}')
                    {
                        max = ReadNumber();
                    }
                }

                ReadChar('}');
                if (max == 0 || (max > 0 && min > max))
                {
                    throw new RegExpException(
                        RegExpException.ErrorType.INVALID_REPEAT_COUNT,
                        firstPos,
                        _pattern);
                }

                break;
            default:
                throw new RegExpException(
                    RegExpException.ErrorType.UNEXPECTED_CHARACTER,
                    _pos - 1,
                    _pattern);
        }

        // Read operator mode
        if (PeekChar(0) == '?')
        {
            ReadChar('?');
            type = RepeatElement.RepeatType.RELUCTANT;
        }
        else if (PeekChar(0) == '+')
        {
            ReadChar('+');
            type = RepeatElement.RepeatType.POSSESSIVE;
        }

        return new RepeatElement(
            elem,
            min,
            max,
            type);
    }

    private Element ParseCharSet()
    {
        CharacterSetElement charset;
        bool repeat = true;

        if (PeekChar(0) == '^')
        {
            ReadChar('^');
            charset = new CharacterSetElement(true);
        }
        else
        {
            charset = new CharacterSetElement(false);
        }

        while (PeekChar(0) > 0 && repeat)
        {
            char start = (char)PeekChar(0);
            switch (start)
            {
                case ']':
                    repeat = false;
                    break;
                case '\\':
                    Element elem = ParseEscapeChar();
                    if (elem is StringElement)
                    {
                        charset.AddCharacters((StringElement)elem);
                    }
                    else
                    {
                        charset.AddCharacterSet((CharacterSetElement)elem);
                    }

                    break;
                default:
                    ReadChar(start);
                    if (PeekChar(0) == '-'
                        && PeekChar(1) > 0
                        && PeekChar(1) != ']')
                    {
                        ReadChar('-');
                        char end = ReadChar();
                        charset.AddRange(FixChar(start), FixChar(end));
                    }
                    else
                    {
                        charset.AddCharacter(FixChar(start));
                    }

                    break;
            }
        }

        return charset;
    }

    private Element ParseChar()
    {
        switch (PeekChar(0))
        {
            case '\\':
                return ParseEscapeChar();
            case '^':
            case '$':
                throw new RegExpException(
                    RegExpException.ErrorType.UNSUPPORTED_SPECIAL_CHARACTER,
                    _pos,
                    _pattern);
            default:
                return new StringElement(FixChar(ReadChar()));
        }
    }

    /// <summary>
    /// Decodes character classes, control characters, escaped punctuation and numeric character escapes.
    /// </summary>
    private Element ParseEscapeChar()
    {
        char c;
        string str;
        int value;

        ReadChar('\\');
        c = ReadChar();
        switch (c)
        {
            case '0':
                c = ReadChar();
                if (c < '0' || c > '3')
                {
                    throw new RegExpException(
                        RegExpException.ErrorType.UNSUPPORTED_ESCAPE_CHARACTER,
                        _pos - 3,
                        _pattern);
                }

                value = c - '0';
                c = (char)PeekChar(0);
                if ('0' <= c && c <= '7')
                {
                    value *= 8;
                    value += ReadChar() - '0';
                    c = (char)PeekChar(0);
                    if ('0' <= c && c <= '7')
                    {
                        value *= 8;
                        value += ReadChar() - '0';
                    }
                }

                return new StringElement(FixChar((char)value));
            case 'x':
                str = ReadChar().ToString() +
                      ReadChar().ToString();
                try
                {
                    value = int.Parse(
                        str,
                        NumberStyles.AllowHexSpecifier);
                    return new StringElement(FixChar((char)value));
                }
                catch (FormatException)
                {
                    throw new RegExpException(
                        RegExpException.ErrorType.UNSUPPORTED_ESCAPE_CHARACTER,
                        _pos - str.Length - 2,
                        _pattern);
                }
            case 'u':
                str = ReadChar().ToString() +
                      ReadChar().ToString() +
                      ReadChar().ToString() +
                      ReadChar().ToString();
                try
                {
                    value = int.Parse(
                        str,
                        NumberStyles.AllowHexSpecifier);
                    return new StringElement(FixChar((char)value));
                }
                catch (FormatException)
                {
                    throw new RegExpException(
                        RegExpException.ErrorType.UNSUPPORTED_ESCAPE_CHARACTER,
                        _pos - str.Length - 2,
                        _pattern);
                }
            case 't':
                return new StringElement('\t');
            case 'n':
                return new StringElement('\n');
            case 'r':
                return new StringElement('\r');
            case 'f':
                return new StringElement('\f');
            case 'a':
                return new StringElement('\u0007');
            case 'e':
                return new StringElement('\u001B');
            case 'd':
                return CharacterSetElement.Digit;
            case 'D':
                return CharacterSetElement.NonDigit;
            case 's':
                return CharacterSetElement.Whitespace;
            case 'S':
                return CharacterSetElement.NonWhitespace;
            case 'w':
                return CharacterSetElement.Word;
            case 'W':
                return CharacterSetElement.NonWord;
            default:
                if (('A' <= c && c <= 'Z') || ('a' <= c && c <= 'z'))
                {
                    throw new RegExpException(
                        RegExpException.ErrorType.UNSUPPORTED_ESCAPE_CHARACTER,
                        _pos - 2,
                        _pattern);
                }

                return new StringElement(FixChar(c));
        }
    }

    private char FixChar(char c)
    {
        return _ignoreCase ? char.ToLowerInvariant(c) : c;
    }

    private int ReadNumber()
    {
        var buf = new StringBuilder();
        int c;

        c = PeekChar(0);
        while ('0' <= c && c <= '9')
        {
            buf.Append(ReadChar());
            c = PeekChar(0);
        }

        if (buf.Length <= 0)
        {
            throw new RegExpException(
                RegExpException.ErrorType.UNEXPECTED_CHARACTER,
                _pos,
                _pattern);
        }

        return int.Parse(buf.ToString());
    }

    private char ReadChar()
    {
        int c = PeekChar(0);

        if (c < 0)
        {
            throw new RegExpException(
                RegExpException.ErrorType.UNTERMINATED_PATTERN,
                _pos,
                _pattern);
        }
        else
        {
            _pos++;
            return (char)c;
        }
    }

    private char ReadChar(char c)
    {
        if (c != ReadChar())
        {
            throw new RegExpException(
                RegExpException.ErrorType.UNEXPECTED_CHARACTER,
                _pos - 1,
                _pattern);
        }

        return c;
    }

    private int PeekChar(int count)
    {
        if (_pos + count < _pattern.Length)
        {
            return _pattern[_pos + count];
        }
        else
        {
            return -1;
        }
    }

    /// <summary>Coalesces adjacent literals before linking the remaining elements into a concatenation.</summary>
    private Element CombineElements(List<Element> list)
    {
        Element elem;
        int i;
        // Concatenate string elements
        Element prev = list[0];
        for (i = 1; i < list.Count; i++)
        {
            elem = list[i];
            if (prev is StringElement
                && elem is StringElement)
            {
                string str = ((StringElement)prev).GetString() +
                             ((StringElement)elem).GetString();
                elem = new StringElement(str);
                list.RemoveAt(i);
                list[i - 1] = elem;
                i--;
            }

            prev = elem;
        }

        // Combine all remaining elements
        elem = list[list.Count - 1];
        for (i = list.Count - 2; i >= 0; i--)
        {
            prev = list[i];
            elem = new CombineElement(prev, elem);
        }

        return elem;
    }
}
