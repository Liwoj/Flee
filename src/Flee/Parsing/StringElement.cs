// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * StringElement.cs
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

namespace Flee.Parsing
{
    /**
     * A regular expression string element. This element only matches
     * an exact string. Once created, the string element is immutable.
     */
    internal class StringElement : Element
    {
        private readonly string _value;
        public StringElement(char c)
            : this(c.ToString())
        {
        }

        public StringElement(string str)
        {
            _value = str;
        }

        public string GetString()
        {
            return _value;
        }

        public override object Clone()
        {
            return this;
        }

        public override int Match(Matcher m,
                                  ReaderBuffer buffer,
                                  int start,
                                  int skip)
        {
            if (skip != 0)
            {
                return -1;
            }
            for (int i = 0; i < _value.Length; i++)
            {
                var c = buffer.Peek(start + i);
                if (c < 0)
                {
                    m.SetReadEndOfString();
                    return -1;
                }
                if (m.IsCaseInsensitive())
                {
                    c = (int)Char.ToLowerInvariant((char)c);
                }
                if (c != (int)_value[i])
                {
                    return -1;
                }
            }
            return _value.Length;
        }

        public override void PrintTo(TextWriter output, string indent)
        {
            output.WriteLine(indent + "'" + _value + "'");
        }
    }
}
