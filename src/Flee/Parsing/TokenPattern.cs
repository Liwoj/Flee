// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * TokenPattern.cs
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

namespace Flee.Parsing;

/**
 * A token pattern. This class contains the definition of a token
 * (i.e. it's pattern), and allows testing a string against this
 * pattern. A token pattern is uniquely identified by an integer id,
 * that must be provided upon creation.
 *

 */
internal sealed class TokenPattern
{
    public enum PatternType
    {
        /**
         * The string pattern type is used for tokens that only
         * match an exact string.
         */
        STRING,

        /**
         * The regular expression pattern type is used for tokens
         * that match a regular expression.
         */
        REGEXP
    }

    public TokenPattern(
        int id,
        string name,
        PatternType type,
        string pattern)
    {
        Id = id;
        Name = name;
        Type = type;
        Pattern = pattern;
    }

    public int Id { get; }
    public string Name { get; }
    public PatternType Type { get; }
    public string Pattern { get; }
    public bool Ignore { get; set; }

    public string? DebugInfo { get; set; }

    public override string ToString()
    {
        var buffer = new StringBuilder();

        buffer.Append(Name);
        buffer.Append(" (");
        buffer.Append(Id);
        buffer.Append("): ");
        switch (Type)
        {
            case PatternType.STRING:
                buffer.Append("\"");
                buffer.Append(Pattern);
                buffer.Append("\"");
                break;
            case PatternType.REGEXP:
                buffer.Append("<<");
                buffer.Append(Pattern);
                buffer.Append(">>");
                break;
        }

        if (Ignore)
        {
            buffer.Append(" IGNORE");
        }

        if (DebugInfo != null)
        {
            buffer.Append("\n  ");
            buffer.Append(DebugInfo);
        }

        return buffer.ToString();
    }

    public string ToShortString()
    {
        var buffer = new StringBuilder();
        int newline = Pattern.IndexOf('\n');

        if (Type == PatternType.STRING)
        {
            buffer.Append("\"");
            if (newline >= 0)
            {
                if (newline > 0 && Pattern[newline - 1] == '\r')
                {
                    newline--;
                }

                buffer.Append(Pattern.Substring(0, newline));
                buffer.Append("(...)");
            }
            else
            {
                buffer.Append(Pattern);
            }

            buffer.Append("\"");
        }
        else
        {
            buffer.Append("<");
            buffer.Append(Name);
            buffer.Append(">");
        }

        return buffer.ToString();
    }
}
