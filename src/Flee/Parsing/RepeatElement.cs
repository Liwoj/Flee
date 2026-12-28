// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * RepeatElement.cs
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

/// <summary>
/// Applies repetition bounds and controls the order in which match lengths are offered during backtracking.
/// </summary>
internal class RepeatElement : Element
{
    public enum RepeatType
    {
        GREEDY = 1,
        RELUCTANT = 2,
        POSSESSIVE = 3
    }

    private readonly Element _elem;
    private readonly int _min;
    private readonly int _max;
    private readonly RepeatType _type;
    private int _matchStart;
    private int _possessiveMatchStart;

    private int _possessiveMatchLength;

    // Reusable scratch buffers for backtracking matches; each cloned parser gets its own
    // RepeatElement instance, and buffers above MaxRetainedBufferSize are released after use.
    private const int MaxRetainedBufferSize = 256;
    private BitArray? _matches;
    private int _maxMatchLength;
    private List<int>? _matchLengths;
    private Stack<MatchFrame>? _matchStack;

    /// <summary>
    /// Records a position, accumulated length, repetition count and next child match to try during iterative
    /// search.
    /// </summary>
    private readonly struct MatchFrame
    {
        public readonly int Start;
        public readonly int Length;
        public readonly int Count;
        public readonly int Attempt;

        public MatchFrame(
            int start,
            int length,
            int count,
            int attempt)
        {
            Start = start;
            Length = length;
            Count = count;
            Attempt = attempt;
        }
    }

    public RepeatElement(
        Element elem,
        int min,
        int max,
        RepeatType type)
    {
        _elem = elem;
        _min = min;
        if (max <= 0)
        {
            _max = int.MaxValue;
        }
        else
        {
            _max = max;
        }

        _type = type;
        _matchStart = -1;
        _possessiveMatchStart = -1;
        _possessiveMatchLength = -1;
        _matches = null;
        _maxMatchLength = -1;
        _matchLengths = null;
        _matchStack = null;
    }

    public override object Clone()
    {
        return new RepeatElement(
            (Element)_elem.Clone(),
            _min,
            _max,
            _type);
    }

    /// <summary>Starts a new search when skip is zero. Possessive repetition offers only its first result.</summary>
    public override int Match(
        Matcher m,
        ReaderBuffer buffer,
        int start,
        int skip)
    {
        if (skip == 0)
        {
            // Invalidate cached match position while keeping normal-sized scratch buffers for reuse;
            // release oversized _matchLengths so pathological tokens are not retained past skip == 0.
            _matchStart = -1;
            _possessiveMatchStart = -1;
            _possessiveMatchLength = -1;
            if (_matchLengths != null && _matchLengths.Capacity > MaxRetainedBufferSize)
            {
                _matchLengths = null;
            }
        }

        switch (_type)
        {
            case RepeatType.GREEDY:
                return MatchGreedy(
                    m,
                    buffer,
                    start,
                    skip);
            case RepeatType.RELUCTANT:
                return MatchReluctant(
                    m,
                    buffer,
                    start,
                    skip);
            case RepeatType.POSSESSIVE:
                if (skip == 0)
                {
                    return MatchPossessive(
                        m,
                        buffer,
                        start,
                        0);
                }

                break;
        }

        return -1;
    }

    /// <summary>
    /// Tries a single forward pass first. Backtracking considers the remaining reachable lengths from longest
    /// to shortest, excluding the result already returned.
    /// </summary>
    private int MatchGreedy(
        Matcher m,
        ReaderBuffer buffer,
        int start,
        int skip)
    {
        // Check for simple case
        if (skip == 0)
        {
            int length = MatchPossessive(
                m,
                buffer,
                start,
                0);
            if (length >= 0)
            {
                _possessiveMatchStart = start;
                _possessiveMatchLength = length;
                return length;
            }

            // If a greedy prefix matched but fell short of _min (e.g. "(aa|aaa){2}" on "aaaa"),
            // fall back to full search so suboptimal greedy steps do not hide valid matches.
            if (_min > 1 && _elem.Match(
                    m,
                    buffer,
                    start,
                    0) > 0)
            {
                PopulateMatches(m, buffer, start);
                if (_matchLengths != null && _matchLengths.Count > 0)
                {
                    _possessiveMatchStart = start;
                    _possessiveMatchLength = _matchLengths[_matchLengths.Count - 1];
                    return _possessiveMatchLength;
                }
            }

            return -1;
        }

        // Find all matches
        if (_matchStart != start)
        {
            PopulateMatches(m, buffer, start);

            // Ensure the length already returned by skip == 0 at this start sits at index Count - 1
            // so backtracking (skip >= 1) visits every remaining reachable length longest-first
            // without skipping a true longest match that MatchPossessive missed.
            if (_possessiveMatchStart == start &&
                _possessiveMatchLength >= 0 &&
                _matchLengths != null &&
                _matchLengths.Count > 0 &&
                _matchLengths[_matchLengths.Count - 1] != _possessiveMatchLength)
            {
                int existingIndex = _matchLengths.IndexOf(_possessiveMatchLength);
                if (existingIndex >= 0)
                {
                    _matchLengths.RemoveAt(existingIndex);
                    _matchLengths.Add(_possessiveMatchLength);
                }
            }
        }

        // Find first non-skipped match (longest first)
        if (_matchLengths == null || skip < 0 || skip >= _matchLengths.Count)
        {
            return -1;
        }

        return _matchLengths[_matchLengths.Count - 1 - skip];
    }

    /// <summary>Offers distinct reachable lengths from shortest to longest.</summary>
    private int MatchReluctant(
        Matcher m,
        ReaderBuffer buffer,
        int start,
        int skip)
    {
        if (_matchStart != start)
        {
            PopulateMatches(m, buffer, start);
        }

        // Find first non-skipped match (shortest first)
        if (_matchLengths == null || skip < 0 || skip >= _matchLengths.Count)
        {
            return -1;
        }

        return _matchLengths[skip];
    }

    /// <summary>
    /// Collects reachable lengths for one start position. Keeps the cache invalid until enumeration succeeds.
    /// </summary>
    private void PopulateMatches(
        Matcher m,
        ReaderBuffer buffer,
        int start)
    {
        _matchStart = -1;
        if (_matches == null || _matches.Length > MaxRetainedBufferSize)
        {
            _matches = new BitArray(16);
        }
        else
        {
            _matches.SetAll(false);
        }

        _maxMatchLength = -1;
        try
        {
            FindMatches(m, buffer, start);
            BuildMatchLengths();
            _matchStart = start;
        }
        finally
        {
            // Release oversized _matches after pathological inputs so normal tokens stay compact.
            if (_matches != null && _matches.Length > MaxRetainedBufferSize)
            {
                _matches = null;
            }
        }
    }

    /// <summary>Repeats the first available child match without reconsidering earlier choices.</summary>
    private int MatchPossessive(
        Matcher m,
        ReaderBuffer buffer,
        int start,
        int count)
    {
        int length = 0;
        int subLength = 1;

        // Match as many elements as possible
        while (subLength > 0 && count < _max)
        {
            subLength = _elem.Match(
                m,
                buffer,
                start + length,
                0);
            if (subLength >= 0)
            {
                count++;
                length += subLength;
            }
        }

        // Return result
        if (_min <= count && count <= _max)
        {
            return length;
        }
        else
        {
            return -1;
        }
    }

    private void SetMatch(int length)
    {
        BitArray matches = _matches!;
        if (matches.Length <= length)
        {
            int newLength = matches.Length < 16 ? 16 : matches.Length;
            while (newLength <= length)
            {
                newLength = newLength > int.MaxValue / 2 ? length + 1 : newLength * 2;
            }

            matches.Length = newLength;
        }

        matches[length] = true;
        if (length > _maxMatchLength)
        {
            _maxMatchLength = length;
        }
    }

    /// <summary>
    /// Enumerates the recorded lengths in ascending order so both greedy and reluctant searches can reuse the
    /// same representation.
    /// </summary>
    private void BuildMatchLengths()
    {
        BitArray matches = _matches!;
        if (_matchLengths == null || _matchLengths.Capacity > MaxRetainedBufferSize)
        {
            _matchLengths = new List<int>(8);
        }
        else
        {
            _matchLengths.Clear();
        }

        for (int i = 0; i <= _maxMatchLength; i++)
        {
            if (matches[i])
            {
                _matchLengths.Add(i);
            }
        }
    }

    /// <summary>
    /// Explores alternative repetitions on an explicit stack. A zero-length child cannot advance the search,
    /// so that path stops after checking the minimum.
    /// </summary>
    private void FindMatches(
        Matcher m,
        ReaderBuffer buffer,
        int initialStart)
    {
        Stack<MatchFrame> stack = _matchStack ??= new Stack<MatchFrame>(8);
        stack.Clear();
        stack.Push(
            new MatchFrame(
                initialStart,
                0,
                0,
                0));
        int peakStackCount = 1;

        try
        {
            while (stack.Count > 0)
            {
                MatchFrame frame = stack.Pop();

                // Check match ending here
                if (frame.Count > _max)
                {
                    continue;
                }

                if (_min <= frame.Count && frame.Attempt == 0)
                {
                    SetMatch(frame.Length);
                }

                // Check element match
                int subLength = _elem.Match(
                    m,
                    buffer,
                    frame.Start,
                    frame.Attempt);
                if (subLength < 0)
                {
                    continue;
                }
                else if (subLength == 0)
                {
                    if (_min == frame.Count + 1)
                    {
                        SetMatch(frame.Length);
                    }

                    continue;
                }

                // Push subsequent match first so alternative attempt is processed first,
                // matching the original recursive traversal order.
                stack.Push(
                    new MatchFrame(
                        frame.Start + subLength,
                        frame.Length + subLength,
                        frame.Count + 1,
                        0));
                stack.Push(
                    new MatchFrame(
                        frame.Start,
                        frame.Length,
                        frame.Count,
                        frame.Attempt + 1));
                if (stack.Count > peakStackCount)
                {
                    peakStackCount = stack.Count;
                }
            }
        }
        finally
        {
            stack.Clear();
            // Release oversized stack based on peak depth (independent of whether any match succeeded).
            if (peakStackCount > MaxRetainedBufferSize)
            {
                _matchStack = null;
            }
        }
    }

    public override void PrintTo(TextWriter output, string indent)
    {
        output.Write(indent + "Repeat (" + _min + "," + _max + ")");
        if (_type == RepeatType.RELUCTANT)
        {
            output.Write("?");
        }
        else if (_type == RepeatType.POSSESSIVE)
        {
            output.Write("+");
        }

        output.WriteLine();
        _elem.PrintTo(output, indent + "  ");
    }
}
