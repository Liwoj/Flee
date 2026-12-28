// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ProductionPatternElement.cs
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

/// <summary>References a token or production and constrains how often it may occur in an alternative.</summary>
internal class ProductionPatternElement
{
    private readonly bool _token;
    private readonly int _id;
    private readonly int _min;
    private readonly int _max;
    private LookAheadSet? _lookAhead;

    /// <summary>Creates an element with normalized repetition bounds.</summary>
    /// <param name="isToken">Whether the ID identifies a token rather than a production.</param>
    /// <param name="id">The referenced pattern ID.</param>
    /// <param name="min">The required count. Negative values become zero.</param>
    /// <param name="max">Nonpositive means unbounded. Smaller positive bounds are raised to the minimum.</param>
    public ProductionPatternElement(
        bool isToken,
        int id,
        int min,
        int max)
    {
        _token = isToken;
        _id = id;
        if (min < 0)
        {
            min = 0;
        }

        _min = min;
        if (max <= 0)
        {
            max = int.MaxValue;
        }
        else if (max < min)
        {
            max = min;
        }

        _max = max;
        _lookAhead = null;
    }

    public int Id => _id;

    public int MinCount => _min;

    public int MaxCount => _max;

    /// <summary>Stores the prefixes needed to distinguish another occurrence from the following elements.</summary>
    internal LookAheadSet? LookAhead
    {
        get
        {
            return _lookAhead;
        }
        set
        {
            _lookAhead = value;
        }
    }

    public bool IsToken()
    {
        return _token;
    }

    public bool IsProduction()
    {
        return !_token;
    }

    public bool IsMatch(Token? token)
    {
        return IsToken() && token != null && token.Id == _id;
    }

    public override bool Equals(object? obj)
    {
        if (obj is ProductionPatternElement)
        {
            var elem = (ProductionPatternElement)obj;
            return _token == elem._token
                   && _id == elem._id
                   && _min == elem._min
                   && _max == elem._max;
        }
        else
        {
            return false;
        }
    }

    public override int GetHashCode()
    {
        return _id * 37;
    }

    public override string ToString()
    {
        var buffer = new StringBuilder();

        buffer.Append(_id);
        if (_token)
        {
            buffer.Append("(Token)");
        }
        else
        {
            buffer.Append("(Production)");
        }

        if (_min != 1 || _max != 1)
        {
            buffer.Append('{');
            buffer.Append(_min);
            buffer.Append(',');
            buffer.Append(_max);
            buffer.Append('}');
        }

        return buffer.ToString();
    }
}
