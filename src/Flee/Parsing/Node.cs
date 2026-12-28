// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Node.cs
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

namespace Flee.Parsing;

/// <summary>Represents a token or production in the parse tree and carries values supplied by the analyzer.</summary>
internal abstract class Node
{
    private ArrayList? _values;

    internal virtual bool IsHidden()
    {
        return false;
    }

    public abstract int Id
    {
        get;
    }

    public abstract string Name
    {
        get;
    }

    /// <summary>Gets the first known child line, or -1 if no child has a source location.</summary>
    public virtual int StartLine
    {
        get
        {
            for (int i = 0; i < Count; i++)
            {
                int line = GetExistingChild(i).StartLine;
                if (line >= 0)
                {
                    return line;
                }
            }

            return -1;
        }
    }

    /// <summary>Gets the first known child column, or -1 if unavailable.</summary>
    public virtual int StartColumn
    {
        get
        {
            for (int i = 0; i < Count; i++)
            {
                int col = GetExistingChild(i).StartColumn;
                if (col >= 0)
                {
                    return col;
                }
            }

            return -1;
        }
    }

    public virtual int Count => 0;

    public virtual Node? this[int index] => null;

    // Production.AddChild stores only non-null nodes. The index must be within Count.
    internal Node GetExistingChild(int index) => this[index]!;

    /// <summary>Gets the mutable list of analysis results, allocating it on first access.</summary>
    public ArrayList Values
    {
        get
        {
            if (_values == null)
            {
                _values = new ArrayList();
            }

            return _values;
        }
    }

    public object? GetValue(int pos)
    {
        return Values[pos];
    }

    public void AddValue(object? value)
    {
        if (value != null)
        {
            Values.Add(value);
        }
    }

    public void AddValues(ArrayList values)
    {
        if (values != null)
        {
            Values.AddRange(values);
        }
    }
}
