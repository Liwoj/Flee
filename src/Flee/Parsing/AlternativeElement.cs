// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * AlternativeElement.cs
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
      * A regular expression alternative element. This element matches
      * the longest alternative element.
      */
    internal class AlternativeElement : Element
    {
        private readonly Element _elem1;
        private readonly Element _elem2;

        public AlternativeElement(Element first, Element second)
        {
            _elem1 = first;
            _elem2 = second;
        }

        public override object Clone()
        {
            return new AlternativeElement((Element)_elem1.Clone(), (Element)_elem2.Clone());
        }

        public override int Match(Matcher m,
                                  ReaderBuffer buffer,
                                  int start,
                                  int skip)
        {
            int length = 0;
            int length1 = -1;
            int length2 = -1;
            int skip1 = 0;
            int skip2 = 0;

            while (length >= 0 && skip1 + skip2 <= skip)
            {
                length1 = _elem1.Match(m, buffer, start, skip1);
                length2 = _elem2.Match(m, buffer, start, skip2);
                if (length1 >= length2)
                {
                    length = length1;
                    skip1++;
                }
                else
                {
                    length = length2;
                    skip2++;
                }
            }
            return length;
        }

        public override void PrintTo(TextWriter output, string indent)
        {
            output.WriteLine(indent + "Alternative 1");
            _elem1.PrintTo(output, indent + "  ");
            output.WriteLine(indent + "Alternative 2");
            _elem2.PrintTo(output, indent + "  ");
        }
    }
}
