// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Matcher.cs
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
     * A regular expression string matcher. This class handles the
     * matching of a specific string with a specific regular
     * expression. It contains state information about the matching
     * process, as for example the position of the latest match, and a
     * number of flags that were set. This class is not thread-safe.
     */
    internal class Matcher
    {
        private readonly Element _element;
        private ReaderBuffer _buffer;
        private readonly bool _ignoreCase;
        private int _start;
        private int _length;
        private bool _endOfString;

        internal Matcher(Element e, ReaderBuffer buffer, bool ignoreCase)
        {
            this._element = e;
            this._buffer = buffer;
            this._ignoreCase = ignoreCase;
            this._start = 0;
            Reset();
        }

        public bool IsCaseInsensitive()
        {
            return _ignoreCase;
        }

        public void Reset()
        {
            _length = -1;
            _endOfString = false;
        }

        public void Reset(string str)
        {
            Reset(new ReaderBuffer(new StringReader(str)));
        }

        public void Reset(ReaderBuffer buffer)
        {
            this._buffer = buffer;
            Reset();
        }

        public int Start()
        {
            return _start;
        }

        public int End()
        {
            if (_length > 0)
            {
                return _start + _length;
            }
            else
            {
                return _start;
            }
        }

        public int Length()
        {
            return _length;
        }

        public bool HasReadEndOfString()
        {
            return _endOfString;
        }

        public bool MatchFromBeginning()
        {
            return MatchFrom(0);
        }

        public bool MatchFrom(int pos)
        {
            Reset();
            _start = pos;
            _length = _element.Match(this, _buffer, _start, 0);
            return _length >= 0;
        }

        public override string ToString()
        {
            if (_length <= 0)
            {
                return "";
            }
            else
            {
                return _buffer.Substring(_buffer.Position + _start, _length);
            }
        }

        internal void SetReadEndOfString()
        {
            _endOfString = true;
        }
    }
}
