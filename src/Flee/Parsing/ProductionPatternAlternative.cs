// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ProductionPatternAlternative.cs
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

/// <summary>
/// Describes one way to match a production as an ordered sequence of tokens and production references.
/// </summary>
internal class ProductionPatternAlternative
{
    private ProductionPattern? _pattern;
    private readonly List<ProductionPatternElement> _elements = new List<ProductionPatternElement>();
    private LookAheadSet? _lookAhead = null;

    public ProductionPatternAlternative()
    {
    }

    // AddAlternative attaches the alternative before recursion checks and parsing.
    public ProductionPattern Pattern => _pattern!;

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

    // CalculateLookAhead sets every alternative before finding conflicts or unions.
    internal LookAheadSet CalculatedLookAhead => _lookAhead!;

    public int Count => _elements.Count;

    public ProductionPatternElement this[int index] => _elements[index];

    /// <summary>Checks for a reference to the owning production before any required element consumes input.</summary>
    public bool IsLeftRecursive()
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            ProductionPatternElement elem = _elements[i];
            if (elem.Id == Pattern.Id)
            {
                return true;
            }
            else if (elem.MinCount > 0)
            {
                break;
            }
        }

        return false;
    }

    public bool IsMatchingEmpty()
    {
        return GetMinElementCount() == 0;
    }

    internal void SetPattern(ProductionPattern pattern)
    {
        _pattern = pattern;
    }

    /// <summary>Sums the minimum occurrence counts without expanding referenced productions.</summary>
    public int GetMinElementCount()
    {
        int min = 0;

        for (int i = 0; i < _elements.Count; i++)
        {
            ProductionPatternElement elem = _elements[i];
            min += elem.MinCount;
        }

        return min;
    }

    public void AddToken(int id, int min, int max)
    {
        AddElement(
            new ProductionPatternElement(
                true,
                id,
                min,
                max));
    }

    public void AddProduction(int id, int min, int max)
    {
        AddElement(
            new ProductionPatternElement(
                false,
                id,
                min,
                max));
    }

    public void AddElement(ProductionPatternElement elem)
    {
        _elements.Add(elem);
    }

    /// <summary>Copies the referenced token or production with new occurrence bounds.</summary>
    public void AddElement(
        ProductionPatternElement elem,
        int min,
        int max)
    {
        if (elem.IsToken())
        {
            AddToken(elem.Id, min, max);
        }
        else
        {
            AddProduction(elem.Id, min, max);
        }
    }

    public override bool Equals(object? obj)
    {
        if (obj is ProductionPatternAlternative)
        {
            return Equals((ProductionPatternAlternative)obj);
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Compares element sequences independently of their owning productions and calculated look-ahead.
    /// </summary>
    public bool Equals(ProductionPatternAlternative alt)
    {
        if (_elements.Count != alt._elements.Count)
        {
            return false;
        }

        for (int i = 0; i < _elements.Count; i++)
        {
            if (!_elements[i].Equals(alt._elements[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
    {
        return _elements.Count.GetHashCode();
    }

    public override string ToString()
    {
        var buffer = new StringBuilder();

        for (int i = 0; i < _elements.Count; i++)
        {
            if (i > 0)
            {
                buffer.Append(" ");
            }

            buffer.Append(_elements[i]);
        }

        return buffer.ToString();
    }
}
