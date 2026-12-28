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

namespace Flee.Parsing;

/// <summary>
/// Maintains the current input and match result for one compiled expression. A matcher is mutable and must
/// not be used concurrently.
/// </summary>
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
        _element = e;
        _buffer = buffer;
        _ignoreCase = ignoreCase;
        _start = 0;
        Reset();
    }

    public bool IsCaseInsensitive()
    {
        return _ignoreCase;
    }

    /// <summary>Clears the previous length and end-of-input flag without replacing or rewinding the buffer.</summary>
    public void Reset()
    {
        _length = -1;
        _endOfString = false;
    }

    public void Reset(string str)
    {
        Reset(new ReaderBuffer(new StringReader(str)));
    }

    /// <summary>Reuses the compiled elements with a new input buffer and clears the previous match result.</summary>
    public void Reset(ReaderBuffer buffer)
    {
        _buffer = buffer;
        Reset();
    }

    public int Start()
    {
        return _start;
    }

    /// <summary>Gets the exclusive end offset, or the start offset for an empty or unsuccessful match.</summary>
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

    /// <summary>
    /// Gets the matched character count. Zero denotes an empty match and -1 denotes failure or a reset.
    /// </summary>
    public int Length()
    {
        return _length;
    }

    /// <summary>Indicates whether matching probed the end of input, even if a shorter match succeeded.</summary>
    public bool HasReadEndOfString()
    {
        return _endOfString;
    }

    /// <summary>Attempts a match at the current buffer position without consuming input.</summary>
    public bool MatchFromBeginning()
    {
        return MatchFrom(0);
    }

    /// <summary>Attempts a match at the specified offset without searching later positions.</summary>
    /// <param name="pos">The zero-based character offset relative to the buffer's current position.</param>
    /// <returns>True for any successful match, including an empty match.</returns>
    public bool MatchFrom(int pos)
    {
        Reset();
        _start = pos;
        _length = _element.Match(
            this,
            _buffer,
            _start,
            0);
        return _length >= 0;
    }

    /// <summary>
    /// Returns the matched text. Use <see cref="Length"/> to distinguish failure from an empty match.
    /// </summary>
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
