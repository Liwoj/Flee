// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * TokenMatch.cs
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
 * Copyright (c) 2009 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

namespace Flee.Parsing;

/// <summary>Tracks the longest positive match reported for one token position.</summary>
internal class TokenMatch
{
    private int _length = 0;
    private TokenPattern? _pattern = null;

    public void Clear()
    {
        _length = 0;
        _pattern = null;
    }

    public int Length => _length;

    public TokenPattern? Pattern => _pattern;

    /// <summary>
    /// Replaces the candidate only for a strictly longer match. Equal lengths preserve the first candidate
    /// regardless of token ID.
    /// </summary>
    /// <param name="length">Number of characters matched at the current position.</param>
    /// <param name="pattern">Pattern responsible for this match.</param>
    public void Update(int length, TokenPattern pattern)
    {
        if (_length < length)
        {
            _length = length;
            _pattern = pattern;
        }
    }
}
