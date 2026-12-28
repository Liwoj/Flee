// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ParserCreationException.cs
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

using System.Collections;
using System.Text;

namespace Flee.Parsing;

/// <summary>Reports a token or grammar definition that prevents the tokenizer or parser from being prepared.</summary>
internal class ParserCreationException : Exception
{
    /// <summary>Identifies the kind of configuration or grammar failure.</summary>
    public enum ErrorType
    {
        /// <summary>An internal parser or tokenizer invariant failed.</summary>
        INTERNAL,

        /// <summary>The parser configuration is incomplete, for example when no start production exists.</summary>
        INVALID_PARSER,

        /// <summary>A token pattern has an unknown type or could not be compiled.</summary>
        INVALID_TOKEN,

        /// <summary>A production violates a grammar constraint or references an unknown rule.</summary>
        INVALID_PRODUCTION,

        /// <summary>Production expansion revisited a rule without consuming input.</summary>
        INFINITE_LOOP,

        /// <summary>Token look-ahead could not distinguish competing paths.</summary>
        INHERENT_AMBIGUITY
    }

    private readonly ErrorType _type;
    private readonly string? _name;
    private readonly string? _info;
    private readonly ArrayList? _details;

    public ParserCreationException(
        ErrorType type,
        string? info)
        : this(type, null, info)
    {
    }

    public ParserCreationException(
        ErrorType type,
        string? name,
        string? info)
        : this(
            type,
            name,
            info,
            null)
    {
    }

    public ParserCreationException(
        ErrorType type,
        string? name,
        string? info,
        ArrayList? details)
    {
        _type = type;
        _name = name;
        _info = info;
        _details = details;
    }

    public ErrorType Type => _type;

    public ErrorType GetErrorType()
    {
        return Type;
    }

    /// <summary>Gets the affected token or production name when available.</summary>
    public string? Name => _name;

    public string? GetName()
    {
        return Name;
    }

    public string? Info => _info;

    public string? GetInfo()
    {
        return Info;
    }

    /// <summary>Formats additional diagnostic items, such as conflicting token descriptions.</summary>
    public string? Details
    {
        get
        {
            var buffer = new StringBuilder();

            if (_details == null)
            {
                return null;
            }

            for (int i = 0; i < _details.Count; i++)
            {
                if (i > 0)
                {
                    buffer.Append(", ");
                    if (i + 1 == _details.Count)
                    {
                        buffer.Append("and ");
                    }
                }

                buffer.Append(_details[i]);
            }

            return buffer.ToString();
        }
    }

    public string? GetDetails()
    {
        return Details;
    }

    public override string Message
    {
        get
        {
            var buffer = new StringBuilder();

            switch (_type)
            {
                case ErrorType.INVALID_PARSER:
                    buffer.Append("parser is invalid, as ");
                    buffer.Append(_info);
                    break;
                case ErrorType.INVALID_TOKEN:
                    buffer.Append("token '");
                    buffer.Append(_name);
                    buffer.Append("' is invalid, as ");
                    buffer.Append(_info);
                    break;
                case ErrorType.INVALID_PRODUCTION:
                    buffer.Append("production '");
                    buffer.Append(_name);
                    buffer.Append("' is invalid, as ");
                    buffer.Append(_info);
                    break;
                case ErrorType.INFINITE_LOOP:
                    buffer.Append("infinite loop found in production pattern '");
                    buffer.Append(_name);
                    buffer.Append('\'');
                    break;
                case ErrorType.INHERENT_AMBIGUITY:
                    buffer.Append("inherent ambiguity in production '");
                    buffer.Append(_name);
                    buffer.Append('\'');
                    if (_info != null)
                    {
                        buffer.Append(' ');
                        buffer.Append(_info);
                    }

                    if (_details != null)
                    {
                        buffer.Append(" starting with ");
                        if (_details.Count > 1)
                        {
                            buffer.Append("tokens ");
                        }
                        else
                        {
                            buffer.Append("token ");
                        }

                        buffer.Append(Details);
                    }

                    break;
                default:
                    buffer.Append("internal error");
                    break;
            }

            return buffer.ToString();
        }
    }

    public string GetMessage()
    {
        return Message;
    }
}
