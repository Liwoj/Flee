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

namespace Flee.Parsing
{

    /**
     * A regular expression element repeater. The element repeats the
     * matches from a specified element, attempting to reach the
     * maximum repetition count.
     */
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
        private BitArray? _matches;
        private List<int>? _matchLengths;

        private readonly struct MatchFrame
        {
            public readonly int Start;
            public readonly int Length;
            public readonly int Count;
            public readonly int Attempt;

            public MatchFrame(int start, int length, int count, int attempt)
            {
                Start = start;
                Length = length;
                Count = count;
                Attempt = attempt;
            }
        }

        public RepeatElement(Element elem,
                             int min,
                             int max,
                             RepeatType type)
        {

            this._elem = elem;
            this._min = min;
            if (max <= 0)
            {
                this._max = Int32.MaxValue;
            }
            else
            {
                this._max = max;
            }
            this._type = type;
            this._matchStart = -1;
            this._matches = null;
            this._matchLengths = null;
        }

        public override object Clone()
        {
            return new RepeatElement((Element)_elem.Clone(),
                                     _min,
                                     _max,
                                     _type);
        }

        public override int Match(Matcher m,
                                  ReaderBuffer buffer,
                                  int start,
                                  int skip)
        {
            if (skip == 0)
            {
                _matchStart = -1;
                _matches = null;
                _matchLengths = null;
            }
            switch (_type)
            {
                case RepeatType.GREEDY:
                    return MatchGreedy(m, buffer, start, skip);
                case RepeatType.RELUCTANT:
                    return MatchReluctant(m, buffer, start, skip);
                case RepeatType.POSSESSIVE:
                    if (skip == 0)
                    {
                        return MatchPossessive(m, buffer, start, 0);
                    }
                    break;
            }
            return -1;
        }

        private int MatchGreedy(Matcher m,
                                ReaderBuffer buffer,
                                int start,
                                int skip)
        {
            // Check for simple case
            if (skip == 0)
            {
                return MatchPossessive(m, buffer, start, 0);
            }

            // Find all matches
            if (_matchStart != start)
            {
                _matchStart = start;
                _matches = new BitArray(16);
                FindMatches(m, buffer, start);
                BuildMatchLengths();
            }

            // Find first non-skipped match (longest first)
            if (_matchLengths == null || skip < 0 || skip >= _matchLengths.Count)
            {
                return -1;
            }
            return _matchLengths[_matchLengths.Count - 1 - skip];
        }

        private int MatchReluctant(Matcher m,
                                   ReaderBuffer buffer,
                                   int start,
                                   int skip)
        {
            if (_matchStart != start)
            {
                _matchStart = start;
                _matches = new BitArray(16);
                FindMatches(m, buffer, start);
                BuildMatchLengths();
            }

            // Find first non-skipped match (shortest first)
            if (_matchLengths == null || skip < 0 || skip >= _matchLengths.Count)
            {
                return -1;
            }
            return _matchLengths[skip];
        }

        private int MatchPossessive(Matcher m,
                                    ReaderBuffer buffer,
                                    int start,
                                    int count)
        {
            int length = 0;
            int subLength = 1;

            // Match as many elements as possible
            while (subLength > 0 && count < _max)
            {
                subLength = _elem.Match(m, buffer, start + length, 0);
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
                    newLength = newLength > Int32.MaxValue / 2 ? length + 1 : newLength * 2;
                }
                matches.Length = newLength;
            }
            matches[length] = true;
        }

        private void BuildMatchLengths()
        {
            BitArray matches = _matches!;
            _matchLengths = new List<int>();
            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i])
                {
                    _matchLengths.Add(i);
                }
            }
        }

        private void FindMatches(Matcher m,
                                 ReaderBuffer buffer,
                                 int initialStart)
        {
            var stack = new Stack<MatchFrame>();
            stack.Push(new MatchFrame(initialStart, 0, 0, 0));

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
                int subLength = _elem.Match(m, buffer, frame.Start, frame.Attempt);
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
                stack.Push(new MatchFrame(frame.Start + subLength,
                                          frame.Length + subLength,
                                          frame.Count + 1,
                                          0));
                stack.Push(new MatchFrame(frame.Start,
                                          frame.Length,
                                          frame.Count,
                                          frame.Attempt + 1));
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
}
