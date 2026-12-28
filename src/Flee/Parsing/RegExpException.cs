// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * RegExpException.cs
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
 * Copyright (c) 2003-2005 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using System.Text;

namespace Flee.Parsing;

/// <summary>Reports a regular expression compilation error at a position in the pattern.</summary>
internal class RegExpException : Exception
{
    public enum ErrorType
    {
        /// <summary>The character is invalid at this point in the pattern.</summary>
        UNEXPECTED_CHARACTER,

        /// <summary>The pattern ended before the current construct was complete.</summary>
        UNTERMINATED_PATTERN,

        /// <summary>The chosen engine does not support this special character or modifier.</summary>
        UNSUPPORTED_SPECIAL_CHARACTER,

        /// <summary>The escape sequence is invalid or unsupported.</summary>
        UNSUPPORTED_ESCAPE_CHARACTER,

        /// <summary>The repetition bounds are invalid or cannot be represented by this engine.</summary>
        INVALID_REPEAT_COUNT
    }

    private readonly ErrorType _type;
    private readonly int _position;
    private readonly string _pattern;

    public RegExpException(ErrorType type, int pos, string pattern)
    {
        _type = type;
        _position = pos;
        _pattern = pattern;
    }

    public override string Message => GetMessage();

    public string GetMessage()
    {
        var buffer = new StringBuilder();

        // Append error type name
        switch (_type)
        {
            case ErrorType.UNEXPECTED_CHARACTER:
                buffer.Append("unexpected character");
                break;
            case ErrorType.UNTERMINATED_PATTERN:
                buffer.Append("unterminated pattern");
                break;
            case ErrorType.UNSUPPORTED_SPECIAL_CHARACTER:
                buffer.Append("unsupported character");
                break;
            case ErrorType.UNSUPPORTED_ESCAPE_CHARACTER:
                buffer.Append("unsupported escape character");
                break;
            case ErrorType.INVALID_REPEAT_COUNT:
                buffer.Append("invalid repeat count");
                break;
            default:
                buffer.Append("internal error");
                break;
        }

        // Append erroneous character
        buffer.Append(": ");
        if (_position < _pattern.Length)
        {
            buffer.Append('\'');
            buffer.Append(_pattern.Substring(_position));
            buffer.Append('\'');
        }
        else
        {
            buffer.Append("<end of pattern>");
        }

        // Append position
        buffer.Append(" at position ");
        buffer.Append(_position);

        return buffer.ToString();
    }
}
