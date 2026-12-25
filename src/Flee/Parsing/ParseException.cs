// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ParseException.cs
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

namespace Flee.Parsing
{
    /// <summary>Describes a tokenizer, parser or analysis error and its location in the input.</summary>
    public class ParseException : Exception
    {
        /// <summary>Classifies a parsing error.</summary>
        public enum ErrorType
        {

            /// <summary>The tokenizer or parser encountered an internal error.</summary>
            INTERNAL,

            /// <summary>Reading the input failed.</summary>
            IO,

            /// <summary>The input ended where a token was required.</summary>
            UNEXPECTED_EOF,

            /// <summary>No token pattern matched the input character.</summary>
            UNEXPECTED_CHAR,

            /// <summary>The token was unexpected at this position in the grammar.</summary>
            UNEXPECTED_TOKEN,

            /// <summary>The tokenizer matched a pattern designated as an error.</summary>
            INVALID_TOKEN,

            /// <summary>Analysis of a parse tree node failed.</summary>
            ANALYSIS
        }

        private readonly ErrorType _type;
        private readonly string _info;
        private readonly ArrayList _details;
        private readonly int _line;
        private readonly int _column;


        /// <summary>Creates a parse error at the specified input position.</summary>
        /// <param name="type">The error category.</param>
        /// <param name="info">Additional information, such as the unexpected token.</param>
        /// <param name="line">The input line, or a nonpositive value if unknown.</param>
        /// <param name="column">The input column, or a nonpositive value if unknown.</param>
        public ParseException(ErrorType type,
                              string info,
                              int line,
                              int column)
            : this(type, info, null, line, column)
        {
        }

        /// <summary>Creates a parse error with additional diagnostic details.</summary>
        /// <param name="type">The error category.</param>
        /// <param name="info">Additional information about the error.</param>
        /// <param name="details">Descriptions of expected tokens for an unexpected token error, or null.</param>
        /// <param name="line">The input line, or a nonpositive value if unknown.</param>
        /// <param name="column">The input column, or a nonpositive value if unknown.</param>
        public ParseException(ErrorType type,
                              string info,
                              ArrayList details,
                              int line,
                              int column)
        {

            this._type = type;
            this._info = info;
            this._details = details;
            this._line = line;
            this._column = column;
        }

        
        /// <summary>Gets the category of the parsing error.</summary>
        public ErrorType Type => _type;

        /// <summary>Returns the error category exposed by <see cref="Type"/>.</summary>
        public ErrorType GetErrorType()
        {
            return Type;
        }

        /// <summary>Gets the additional information supplied for this error.</summary>
        public string Info => _info;

        /// <summary>Returns the additional information exposed by <see cref="Info"/>.</summary>
        public string GetInfo()
        {
            return Info;
        }

        /// <summary>Gets a copy of the diagnostic details, or an empty list if none were supplied.</summary>
        public ArrayList Details => _details == null ? new ArrayList() : new ArrayList(_details);

        /// <summary>Returns a copy of the diagnostic details exposed by <see cref="Details"/>.</summary>
        public ArrayList GetDetails()
        {
            return Details;
        }

        /// <summary>Gets the input line where the error occurred.</summary>
        public int Line => _line;

        /// <summary>Returns the input line exposed by <see cref="Line"/>.</summary>
        public int GetLine()
        {
            return Line;
        }

        /// <summary>Gets the input column where the error occurred.</summary>
        public int Column => _column;

        /// <summary>Returns the input column exposed by <see cref="Column"/>.</summary>
        public int GetColumn()
        {
            return _column;
        }

        /// <summary>
        /// Gets the error description, including the location when both line and column are positive.
        /// </summary>
        public override string Message
        {
            get
            {
                StringBuilder buffer = new StringBuilder();

                // Add error description
                buffer.Append(ErrorMessage);

                // Add line and column
                if (_line > 0 && _column > 0)
                {
                    buffer.Append(", on line: ");
                    buffer.Append(_line);
                    buffer.Append(" column: ");
                    buffer.Append(_column);
                }

                return buffer.ToString();
            }
        }

        /// <summary>Returns the formatted description exposed by <see cref="Message"/>.</summary>
        public string GetMessage()
        {
            return Message;
        }

        /// <summary>Gets the error description without the line and column.</summary>
        public string ErrorMessage
        {
            get
            {
                StringBuilder buffer = new StringBuilder();

                // Add type and info
                switch (_type)
                {
                    case ErrorType.IO:
                        buffer.Append("I/O error: ");
                        buffer.Append(_info);
                        break;
                    case ErrorType.UNEXPECTED_EOF:
                        buffer.Append("unexpected end of file");
                        break;
                    case ErrorType.UNEXPECTED_CHAR:
                        buffer.Append("unexpected character '");
                        buffer.Append(_info);
                        buffer.Append("'");
                        break;
                    case ErrorType.UNEXPECTED_TOKEN:
                        buffer.Append("unexpected token ");
                        buffer.Append(_info);
                        if (_details != null)
                        {
                            buffer.Append(", expected ");
                            if (_details.Count > 1)
                            {
                                buffer.Append("one of ");
                            }
                            buffer.Append(GetMessageDetails());
                        }
                        break;
                    case ErrorType.INVALID_TOKEN:
                        buffer.Append(_info);
                        break;
                    case ErrorType.ANALYSIS:
                        buffer.Append(_info);
                        break;
                    default:
                        buffer.Append("internal error");
                        if (_info != null)
                        {
                            buffer.Append(": ");
                            buffer.Append(_info);
                        }
                        break;
                }

                return buffer.ToString();
            }
        }

        /// <summary>
        /// Returns the description without location information exposed by <see cref="ErrorMessage"/>.
        /// </summary>
        public string GetErrorMessage()
        {
            return ErrorMessage;
        }

        private string GetMessageDetails()
        {
            StringBuilder buffer = new StringBuilder();

            for (int i = 0; i < _details.Count; i++)
            {
                if (i > 0)
                {
                    buffer.Append(", ");
                    if (i + 1 == _details.Count)
                    {
                        buffer.Append("or ");
                    }
                }
                buffer.Append(_details[i]);
            }

            return buffer.ToString();
        }
    }
}
