// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Token.cs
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

/// <summary>Represents a matched token with its source spelling and one-based starting line and column.</summary>
internal class Token : Node
{
    private readonly TokenPattern _pattern;
    private readonly string _image;
    private readonly int _startLine;
    private readonly int _startColumn;

    public Token(
        TokenPattern pattern,
        string image,
        int line,
        int col)
    {
        _pattern = pattern;
        _image = image;
        _startLine = line;
        _startColumn = col;
    }

    internal int Offset { get; set; }

    internal SourceSpan Span => new(StartLine, StartColumn, Offset, Image.Length);

    public override int Id => _pattern.Id;

    public override string Name => _pattern.Name;

    public override int StartLine => _startLine;

    public override int StartColumn => _startColumn;

    /// <summary>Gets the original input text, preserving case even when matching ignores it.</summary>
    public string Image => _image;

    internal TokenPattern Pattern => _pattern;

    public override string ToString()
    {
        var buffer = new StringBuilder();
        int newline = _image.IndexOf('\n');

        buffer.Append(_pattern.Name);
        buffer.Append('(');
        buffer.Append(_pattern.Id);
        buffer.Append("): \"");
        if (newline >= 0)
        {
            if (newline > 0 && _image[newline - 1] == '\r')
            {
                newline--;
            }

            buffer.Append(_image.Substring(0, newline));
            buffer.Append("(...)");
        }
        else
        {
            buffer.Append(_image);
        }

        buffer.Append("\", line: ");
        buffer.Append(_startLine);
        buffer.Append(", col: ");
        buffer.Append(_startColumn);

        return buffer.ToString();
    }

    public string ToShortString()
    {
        var buffer = new StringBuilder();
        int newline = _image.IndexOf('\n');

        buffer.Append('"');
        if (newline >= 0)
        {
            if (newline > 0 && _image[newline - 1] == '\r')
            {
                newline--;
            }

            buffer.Append(_image.Substring(0, newline));
            buffer.Append("(...)");
        }
        else
        {
            buffer.Append(_image);
        }

        buffer.Append('"');
        if (_pattern.Type == TokenPattern.PatternType.REGEXP)
        {
            buffer.Append(" <");
            buffer.Append(_pattern.Name);
            buffer.Append('>');
        }

        return buffer.ToString();
    }
}
