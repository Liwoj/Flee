// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Analyzer.cs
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

using System.Collections;

namespace Flee.Parsing;

/// <summary>Provides callbacks for analyzing parse tree nodes.</summary>
internal class Analyzer
{
    public Analyzer()
    {
    }

    /// <summary>
    /// Resets this analyzer when the parser is reset for another
    ///input stream.The default implementation of this method does
    /// nothing.
    /// </summary>
    public virtual void Reset()
    {
        // Default implementation does nothing
    }

    public virtual Production NewProduction(ProductionPattern pattern)
    {
        return new Production(pattern);
    }

    public virtual void Enter(Node node)
    {
    }

    public virtual Node Exit(Node node)
    {
        return node;
    }

    // During recovery, a failed child Exit passes null to this callback.
    public virtual void Child(Production node, Node? child)
    {
        node.AddChild(child);
    }

    protected Node GetChildAt(Node node, int pos)
    {
        if (node == null)
        {
            throw new ParseException(
                ParseException.ErrorType.INTERNAL,
                "attempt to read 'null' parse tree node",
                -1,
                -1);
        }

        Node? child = node[pos];
        if (child == null)
        {
            throw new ParseException(
                ParseException.ErrorType.INTERNAL,
                "node '" + node.Name + "' has no child at " +
                "position " + pos,
                node.StartLine,
                node.StartColumn);
        }

        return child;
    }

    protected ArrayList GetChildValues(Node node)
    {
        var result = new ArrayList();

        for (int i = 0; i < node.Count; i++)
        {
            Node child = node.GetExistingChild(i);
            ArrayList values = child.Values;
            if (values != null)
            {
                result.AddRange(values);
            }
        }

        return result;
    }
}
