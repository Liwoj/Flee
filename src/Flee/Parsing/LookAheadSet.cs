// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * LookAheadSet.cs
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
using System.Collections.Generic;
using System.Text;

namespace Flee.Parsing;

/// <summary>
/// Stores distinct token sequences up to a fixed length. Repetition flags identify conflicts that can persist
/// at every look-ahead depth.
/// </summary>
internal class LookAheadSet
{
    private readonly List<Sequence> _elements = new();
    private readonly int _maxLength;

    public LookAheadSet(int maxLength)
    {
        _maxLength = maxLength;
    }

    public LookAheadSet(int maxLength, LookAheadSet set)
        : this(maxLength)
    {
        AddAll(set);
    }

    public int Size()
    {
        return _elements.Count;
    }

    public int GetMinLength()
    {
        int min = -1;

        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (min < 0 || seq.Length() < min)
            {
                min = seq.Length();
            }
        }

        return (min < 0) ? 0 : min;
    }

    public int GetMaxLength()
    {
        int max = 0;
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.Length() > max)
            {
                max = seq.Length();
            }
        }

        return max;
    }

    public int[] GetInitialTokens()
    {
        var list = new List<int>();
        for (int i = 0; i < _elements.Count; i++)
        {
            if (_elements[i].GetToken(0) is int token && !list.Contains(token))
            {
                list.Add(token);
            }
        }

        int[] result = new int[list.Count];
        list.CopyTo(result);

        return result;
    }

    public bool IsRepetitive()
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.IsRepetitive())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tests whether any sequence matches the upcoming tokens without consuming them.</summary>
    public bool IsNext(Parser parser)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.IsNext(parser))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Compares at most the specified number of tokens from each sequence with the upcoming input.</summary>
    public bool IsNext(Parser parser, int length)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.IsNext(parser, length))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Checks whether a sequence in either set is a prefix of one in the other set.</summary>
    public bool IsOverlap(LookAheadSet set)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            if (set.IsOverlap(_elements[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOverlap(Sequence seq)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence elem = _elements[i];
            if (seq.StartsWith(elem) || elem.StartsWith(seq))
            {
                return true;
            }
        }

        return false;
    }

    private bool Contains(Sequence elem)
    {
        return FindSequence(elem) != null;
    }

    /// <summary>Checks for an identical token sequence in both sets.</summary>
    public bool Intersects(LookAheadSet set)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            if (set.Contains(_elements[i]))
            {
                return true;
            }
        }

        return false;
    }

    private Sequence? FindSequence(Sequence elem)
    {
        for (int i = 0; i < _elements.Count; i++)
        {
            if (_elements[i].Equals(elem))
            {
                return _elements[i];
            }
        }

        return null;
    }

    /// <summary>Truncates the sequence to the look-ahead limit before checking for duplicates.</summary>
    private void Add(Sequence seq)
    {
        if (seq.Length() > _maxLength)
        {
            seq = new Sequence(_maxLength, seq);
        }

        if (!Contains(seq))
        {
            _elements.Add(seq);
        }
    }

    public void Add(int token)
    {
        Add(new Sequence(false, token));
    }

    public void AddAll(LookAheadSet set)
    {
        for (int i = 0; i < set._elements.Count; i++)
        {
            Add(set._elements[i]);
        }
    }

    /// <summary>Adds the empty sequence to represent a path that consumes no tokens.</summary>
    public void AddEmpty()
    {
        Add(new Sequence());
    }

    private void Remove(Sequence seq)
    {
        _elements.Remove(seq);
    }

    public void RemoveAll(LookAheadSet set)
    {
        for (int i = 0; i < set._elements.Count; i++)
        {
            Remove(set._elements[i]);
        }
    }

    /// <summary>Keeps sequences starting with the specified token and removes that first token.</summary>
    public LookAheadSet CreateNextSet(int token)
    {
        var result = new LookAheadSet(_maxLength - 1);
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.GetToken(0) == token)
            {
                result.Add(seq.Subsequence(1));
            }
        }

        return result;
    }

    /// <summary>
    /// Keeps common sequences, marking a sequence repetitive only when both inputs mark it repetitive.
    /// </summary>
    public LookAheadSet CreateIntersection(LookAheadSet set)
    {
        var result = new LookAheadSet(_maxLength);
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq1 = _elements[i];
            Sequence? seq2 = set.FindSequence(seq1);
            if (seq2 != null && seq1.IsRepetitive())
            {
                result.Add(seq2);
            }
            else if (seq2 != null)
            {
                result.Add(seq1);
            }
        }

        return result;
    }

    /// <summary>
    /// Concatenates prefixes with possible continuations up to the length limit. An empty set acts as the
    /// identity and may return the other operand directly.
    /// </summary>
    public LookAheadSet CreateCombination(LookAheadSet set)
    {
        var result = new LookAheadSet(_maxLength);

        // Handle special cases
        if (Size() <= 0)
        {
            return set;
        }
        else if (set.Size() <= 0)
        {
            return this;
        }

        // Create combinations
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence first = _elements[i];
            if (first.Length() >= _maxLength)
            {
                result.Add(first);
            }
            else if (first.Length() <= 0)
            {
                result.AddAll(set);
            }
            else
            {
                for (int j = 0; j < set._elements.Count; j++)
                {
                    Sequence second = set._elements[j];
                    result.Add(first.Concat(_maxLength, second));
                }
            }
        }

        return result;
    }

    /// <summary>Selects sequences from this set that overlap a prefix in the supplied set.</summary>
    public LookAheadSet CreateOverlaps(LookAheadSet set)
    {
        var result = new LookAheadSet(_maxLength);

        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (set.IsOverlap(seq))
            {
                result.Add(seq);
            }
        }

        return result;
    }

    /// <summary>
    /// Removes matching prefixes supplied by the other set to obtain the suffixes still needed for
    /// look-ahead. An empty operand leaves this set unchanged.
    /// </summary>
    public LookAheadSet CreateFilter(LookAheadSet set)
    {
        var result = new LookAheadSet(_maxLength);

        // Handle special cases
        if (Size() <= 0 || set.Size() <= 0)
        {
            return this;
        }

        // Create combinations
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence first = _elements[i];
            for (int j = 0; j < set._elements.Count; j++)
            {
                Sequence second = set._elements[j];
                if (first.StartsWith(second))
                {
                    result.Add(first.Subsequence(second.Length()));
                }
            }
        }

        return result;
    }

    /// <summary>Marks every sequence as potentially repeating during conflict detection.</summary>
    public LookAheadSet CreateRepetitive()
    {
        var result = new LookAheadSet(_maxLength);

        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            if (seq.IsRepetitive())
            {
                result.Add(seq);
            }
            else
            {
                result.Add(new Sequence(true, seq));
            }
        }

        return result;
    }

    public override string ToString()
    {
        return ToString(null);
    }

    public string ToString(Tokenizer? tokenizer)
    {
        var buffer = new StringBuilder();

        buffer.Append("{");
        for (int i = 0; i < _elements.Count; i++)
        {
            Sequence seq = _elements[i];
            buffer.Append("\n  ");
            buffer.Append(seq.ToString(tokenizer));
        }

        buffer.Append("\n}");
        return buffer.ToString();
    }

    /// <summary>Represents a token prefix. Equality compares token IDs independently of the repetition flag.</summary>
    private class Sequence
    {
        private bool _repeat;
        private readonly List<int> _tokens;

        public Sequence()
        {
            _repeat = false;
            _tokens = new List<int>(0);
        }

        public Sequence(bool repeat, int token)
        {
            _repeat = false;
            _tokens = new List<int>(1);
            _tokens.Add(token);
        }

        public Sequence(int length, Sequence seq)
        {
            _repeat = seq._repeat;
            _tokens = new List<int>(length);
            if (seq.Length() < length)
            {
                length = seq.Length();
            }

            for (int i = 0; i < length; i++)
            {
                _tokens.Add(seq._tokens[i]);
            }
        }

        public Sequence(bool repeat, Sequence seq)
        {
            _repeat = repeat;
            _tokens = seq._tokens;
        }

        public int Length()
        {
            return _tokens.Count;
        }

        public int? GetToken(int pos)
        {
            if (pos >= 0 && pos < _tokens.Count)
            {
                return _tokens[pos];
            }
            else
            {
                return null;
            }
        }

        public override bool Equals(object? obj)
        {
            if (obj is Sequence)
            {
                return Equals((Sequence)obj);
            }
            else
            {
                return false;
            }
        }

        public bool Equals(Sequence seq)
        {
            if (_tokens.Count != seq._tokens.Count)
            {
                return false;
            }

            for (int i = 0; i < _tokens.Count; i++)
            {
                if (!_tokens[i].Equals(seq._tokens[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override int GetHashCode()
        {
            return _tokens.Count.GetHashCode();
        }

        public bool StartsWith(Sequence seq)
        {
            if (Length() < seq.Length())
            {
                return false;
            }

            for (int i = 0; i < seq._tokens.Count; i++)
            {
                if (!_tokens[i].Equals(seq._tokens[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public bool IsRepetitive()
        {
            return _repeat;
        }

        public bool IsNext(Parser parser)
        {
            for (int i = 0; i < _tokens.Count; i++)
            {
                int id = _tokens[i];
                Token? token = parser.PeekToken(i);
                if (token == null || token.Id != id)
                {
                    return false;
                }
            }

            return true;
        }

        public bool IsNext(Parser parser, int length)
        {
            if (length > _tokens.Count)
            {
                length = _tokens.Count;
            }

            for (int i = 0; i < length; i++)
            {
                int id = _tokens[i];
                Token? token = parser.PeekToken(i);
                if (token == null || token.Id != id)
                {
                    return false;
                }
            }

            return true;
        }

        public override string ToString()
        {
            return ToString(null);
        }

        public string ToString(Tokenizer? tokenizer)
        {
            var buffer = new StringBuilder();

            if (tokenizer == null)
            {
                // Preserve the original ArrayList.ToString() output when no tokenizer is available.
                buffer.Append(typeof(ArrayList).FullName);
            }
            else
            {
                buffer.Append("[");
                for (int i = 0; i < _tokens.Count; i++)
                {
                    int id = _tokens[i];
                    string? str = tokenizer.GetPatternDescription(id);
                    if (i > 0)
                    {
                        buffer.Append(" ");
                    }

                    buffer.Append(str);
                }

                buffer.Append("]");
            }

            if (_repeat)
            {
                buffer.Append(" *");
            }

            return buffer.ToString();
        }

        public Sequence Concat(int length, Sequence seq)
        {
            var res = new Sequence(length, this);

            if (seq._repeat)
            {
                res._repeat = true;
            }

            length -= Length();
            if (length > seq.Length())
            {
                res._tokens.AddRange(seq._tokens);
            }
            else
            {
                for (int i = 0; i < length; i++)
                {
                    res._tokens.Add(seq._tokens[i]);
                }
            }

            return res;
        }

        public Sequence Subsequence(int start)
        {
            var res = new Sequence(Length(), this);

            while (start > 0 && res._tokens.Count > 0)
            {
                res._tokens.RemoveAt(0);
                start--;
            }

            return res;
        }
    }
}
