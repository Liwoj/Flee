// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Production.cs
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

namespace Flee.Parsing
{

    /**
    * A production node. This class represents a grammar production
    * (i.e. a list of child nodes) in a parse tree. The productions
    * are created by a parser, that adds children a according to a
    * set of production patterns (i.e. grammar rules).
    */
    internal class Production : Node
    {
        private readonly ProductionPattern _pattern;
        private readonly ArrayList _children;

        public Production(ProductionPattern pattern)
        {
            this._pattern = pattern;
            this._children = new ArrayList();
        }

        public override int Id => _pattern.Id;

        public override string Name => _pattern.Name;

        public override int Count => _children.Count;

        public override Node this[int index]
        {
            get
            {
                if (index < 0 || index >= _children.Count)
                {
                    return null;
                }
                else
                {
                    return (Node)_children[index];
                }
            }
        }

        public void AddChild(Node child)
        {
            if (child != null)
            {
                child.SetParent(this);
                _children.Add(child);
            }
        }

        public ProductionPattern Pattern => _pattern;

        public ProductionPattern GetPattern()
        {
            return Pattern;
        }

        internal override bool IsHidden()
        {
            return _pattern.Synthetic;
        }

        public override string ToString()
        {
            return _pattern.Name + '(' + _pattern.Id + ')';
        }
    }
}
