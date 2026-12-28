// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * TokenStringDFA.cs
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
 * Copyright (c) 2004-2009 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using System.Text;

namespace Flee.Parsing;

/// <summary>
/// Matches literal tokens using a deterministic automaton with a direct lookup for ASCII initial characters.
/// </summary>
internal class TokenStringDFA
{
    private readonly DFAState?[] _ascii = new DFAState[128];
    private readonly DFAState _nonAscii = new DFAState();

    public TokenStringDFA()
    {
    }

    /// <summary>Reuses states for common prefixes and records the pattern at the final state.</summary>
    public void AddMatch(string str, bool caseInsensitive, TokenPattern value)
    {
        DFAState? state;
        char c = str[0];
        int start = 0;

        if (caseInsensitive)
        {
            c = char.ToLowerInvariant(c);
        }

        if (c < 128)
        {
            state = _ascii[c];
            if (state == null)
            {
                state = _ascii[c] = new DFAState();
            }

            start++;
        }
        else
        {
            state = _nonAscii;
        }

        for (int i = start; i < str.Length; i++)
        {
            DFAState? next = state.Tree.Find(str[i], caseInsensitive);
            if (next == null)
            {
                next = new DFAState();
                state.Tree.Add(str[i], caseInsensitive, next);
            }

            state = next;
        }

        state.Value = value;
    }

    /// <summary>Follows transitions without consuming input and remembers the last accepting state visited.</summary>
    /// <returns>The longest matching literal pattern, or <see langword="null"/> if no state accepted.</returns>
    public TokenPattern? Match(ReaderBuffer buffer, bool caseInsensitive)
    {
        TokenPattern? result = null;
        DFAState? state;
        int pos = 0;

        int c = buffer.Peek(0);
        if (c < 0)
        {
            return null;
        }

        if (caseInsensitive)
        {
            c = char.ToLowerInvariant((char)c);
        }

        if (c < 128)
        {
            state = _ascii[c];
            if (state == null)
            {
                return null;
            }
            else if (state.Value != null)
            {
                result = state.Value;
            }

            pos++;
        }
        else
        {
            state = _nonAscii;
        }

        while ((c = buffer.Peek(pos)) >= 0)
        {
            state = state.Tree.Find((char)c, caseInsensitive);
            if (state == null)
            {
                break;
            }
            else if (state.Value != null)
            {
                result = state.Value;
            }

            pos++;
        }

        return result;
    }

    public override string ToString()
    {
        var buffer = new StringBuilder();

        for (int i = 0; i < _ascii.Length; i++)
        {
            if (_ascii[i] is DFAState state)
            {
                buffer.Append((char)i);
                if (state.Value != null)
                {
                    buffer.Append(": ");
                    buffer.Append(state.Value);
                    buffer.Append("\n");
                }

                state.Tree.PrintTo(buffer, " ");
            }
        }

        _nonAscii.Tree.PrintTo(buffer, "");
        return buffer.ToString();
    }
}

/// <summary>Represents a literal prefix. A state may both accept a token and lead to longer tokens.</summary>
internal class DFAState
{
    internal TokenPattern? Value;

    internal TransitionTree Tree = new TransitionTree();
}

/// <summary>Indexes the outgoing transitions of a literal prefix by character.</summary>
internal class TransitionTree
{
    // Add initializes both branches and the state whenever the key is nonzero.
    private char _value = '\0';
    private DFAState? _state;
    private TransitionTree? _left;
    private TransitionTree? _right;

    public TransitionTree()
    {
    }

    public DFAState? Find(char c, bool lowerCase)
    {
        if (lowerCase)
        {
            c = char.ToLowerInvariant(c);
        }

        if (_value == '\0' || _value == c)
        {
            return _state;
        }
        else if (_value > c)
        {
            return _left!.Find(c, false);
        }
        else
        {
            return _right!.Find(c, false);
        }
    }

    public void Add(char c, bool lowerCase, DFAState state)
    {
        if (lowerCase)
        {
            c = char.ToLowerInvariant(c);
        }

        if (_value == '\0')
        {
            _value = c;
            _state = state;
            _left = new TransitionTree();
            _right = new TransitionTree();
        }
        else if (_value > c)
        {
            _left!.Add(c, false, state);
        }
        else
        {
            _right!.Add(c, false, state);
        }
    }

    public void PrintTo(StringBuilder buffer, string indent)
    {
        _left?.PrintTo(buffer, indent);
        if (_value != '\0')
        {
            if (buffer.Length > 0 && buffer[buffer.Length - 1] == '\n')
            {
                buffer.Append(indent);
            }

            buffer.Append(_value);
            if (_state!.Value != null)
            {
                buffer.Append(": ");
                buffer.Append(_state.Value);
                buffer.Append("\n");
            }

            _state.Tree.PrintTo(buffer, indent + " ");
        }

        _right?.PrintTo(buffer, indent);
    }
}
