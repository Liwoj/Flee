// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * ParserLogException.cs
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
using System.Text;

namespace Flee.Parsing
{
    internal class ParserLogException : Exception
    {
        private readonly ArrayList _errors = new ArrayList();
        public ParserLogException()
        {
        }
        public override string Message
        {
            get
            {
                StringBuilder buffer = new StringBuilder();

                for (int i = 0; i < Count; i++)
                {
                    if (i > 0)
                    {
                        buffer.Append("\n");
                    }
                    buffer.Append(this[i].Message);
                }
                return buffer.ToString();
            }
        }

        public int Count => _errors.Count;


        public int GetErrorCount()
        {
            return Count;
        }

        public ParseException this[int index] => (ParseException)_errors[index];

        public ParseException GetError(int index)
        {
            return this[index];
        }

        public void AddError(ParseException e)
        {
            _errors.Add(e);
        }

        public string GetMessage()
        {
            return Message;
        }
    }
}
