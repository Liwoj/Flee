// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Element.cs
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

/// <summary>Represents one part of a compiled Grammatica regular expression.</summary>
internal abstract class Element : ICloneable
{
    /// <summary>Creates a matcher-specific copy. Elements without mutable match state can return themselves.</summary>
    public abstract object Clone();

    /// <summary>Tries a match at a fixed offset without consuming the buffer.</summary>
    /// <param name="m">The matcher that records end-of-input probes and supplies case handling.</param>
    /// <param name="buffer">Input to inspect.</param>
    /// <param name="start">Character offset from the buffer's current position.</param>
    /// <param name="skip">Number of earlier matches to bypass when backtracking. Zero starts a fresh attempt.</param>
    /// <returns>The matched length, including zero, or -1 when no further match exists.</returns>
    /// <exception cref="IOException">Reading the input failed.</exception>
    public abstract int Match(
        Matcher m,
        ReaderBuffer buffer,
        int start,
        int skip);

    public abstract void PrintTo(TextWriter output, string indent);
}
