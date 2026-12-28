// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * TokenNFA.cs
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
 * Copyright (c) 2009 Per Cederberg. All rights reserved.
 */

// Corresponding BSD edition (see LICENSES/Grammatica.txt).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved.

// Adapted in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

namespace Flee.Parsing;

/// <summary>
/// Matches multiple regular expressions in one pass by queuing the states reachable at successive input
/// positions.
/// </summary>
internal class TokenNFA
{
    private readonly NFAState?[] _initialChar = new NFAState[128];
    private readonly NFAState _initial = new NFAState();
    private readonly NFAStateQueue _queue = new NFAStateQueue();

    /// <summary>
    /// Compiles a pattern into the shared automaton. A direct ASCII entry is possible when initial
    /// transitions are unambiguous, case-sensitive and do not collide with existing entries.
    /// </summary>
    public void AddRegExpMatch(
        string pattern,
        bool ignoreCase,
        TokenPattern value)
    {
        var parser = new TokenRegExpParser(pattern, ignoreCase);
        string debug = "DFA regexp; " + parser.GetDebugInfo();

        NFATransition[] outgoing = parser.Start.Outgoing;
        bool isAscii = parser.Start.IsAsciiOutgoing();
        for (int i = 0; isAscii && i < 128; i++)
        {
            bool match = false;
            for (int j = 0; j < outgoing.Length; j++)
            {
                if (outgoing[j].Match((char)i))
                {
                    if (match)
                    {
                        isAscii = false;
                        break;
                    }

                    match = true;
                }
            }

            if (match && _initialChar[i] != null)
            {
                isAscii = false;
            }
        }

        if (parser.Start.Incoming.Length > 0)
        {
            _initial.AddOut(new NFAEpsilonTransition(parser.Start));
            debug += ", uses initial epsilon";
        }
        else if (isAscii && !ignoreCase)
        {
            for (int i = 0; isAscii && i < 128; i++)
            {
                for (int j = 0; j < outgoing.Length; j++)
                {
                    if (outgoing[j].Match((char)i))
                    {
                        _initialChar[i] = outgoing[j].State;
                    }
                }
            }

            debug += ", uses ASCII lookup";
        }
        else
        {
            parser.Start.MergeInto(_initial);
            debug += ", uses initial state";
        }

        parser.End.Value = value;
        value.DebugInfo = debug;
    }

    /// <summary>
    /// Reports accepting states to the shared token match. Crossing the queue marker advances the matched
    /// length by one character.
    /// </summary>
    public void Match(ReaderBuffer buffer, TokenMatch match)
    {
        int pos = 1;
        NFAState? state;

        // The first step of the match loop has been unrolled and
        // optimized for performance below.
        _queue.Clear();
        int peekChar = buffer.Peek(0);
        if (0 <= peekChar && peekChar < 128)
        {
            state = _initialChar[peekChar];
            if (state != null)
            {
                _queue.AddLast(state);
            }
        }

        if (peekChar >= 0)
        {
            _initial.MatchTransitions((char)peekChar, _queue, true);
        }

        _queue.MarkEnd();
        peekChar = buffer.Peek(1);

        // The remaining match loop processes all subsequent states
        while (!_queue.Empty)
        {
            if (_queue.Marked)
            {
                pos++;
                peekChar = buffer.Peek(pos);
                _queue.MarkEnd();
            }

            state = _queue.RemoveFirst()!; // The loop only runs while the queue is non-empty.
            if (state.Value is TokenPattern pattern)
            {
                match.Update(pos, pattern);
            }

            if (peekChar >= 0)
            {
                state.MatchTransitions((char)peekChar, _queue, false);
            }
        }
    }
}

/// <summary>Represents a point in the automaton. A token pattern on the state indicates acceptance.</summary>
internal class NFAState
{
    private NFATransition[]? _incoming = [];
    private NFATransition[]? _outgoing = [];

    internal NFATransition[] Incoming => _incoming ?? throw Consumed();

    internal NFATransition[] Outgoing => _outgoing ?? throw Consumed();

    internal TokenPattern? Value
    {
        get
        {
            EnsureActive();

            return field;
        }
        set
        {
            EnsureActive();
            field = value;
        }
    }

    private bool EpsilonOut { get; set; }

    private static InvalidOperationException Consumed() => new("The NFA state has already been merged.");

    internal void EnsureActive()
    {
        if (_outgoing is null)
        {
            throw Consumed();
        }
    }

    public bool HasTransitions()
    {
        return Incoming.Length > 0 || Outgoing.Length > 0;
    }

    public bool IsAsciiOutgoing()
    {
        foreach (NFATransition trans in Outgoing)
        {
            if (!trans.IsAscii())
            {
                return false;
            }
        }

        return true;
    }

    public NFAState AddOut(char ch, bool ignoreCase, NFAState? state)
    {
        state ??= new NFAState();
        if (ignoreCase)
        {
            char lower = char.ToLowerInvariant(ch);
            char upper = char.ToUpperInvariant(ch);
            AddOut(new NFACharTransition(lower, state));
            if (upper != lower)
            {
                AddOut(new NFACharTransition(upper, state));
            }

            return state;
        }

        return AddOut(new NFACharTransition(ch, state));
    }

    public NFAState AddOut(NFATransition trans)
    {
        if (trans is null)
        {
            throw new ArgumentNullException(nameof(trans));
        }

        // Register both ends here. Constructing a transition must not mutate its target.
        EnsureActive();
        NFAState target = trans.State;
        target.AddIn(trans);
        AppendOutgoing(trans);

        return target;
    }

    private void AddIn(NFATransition trans)
    {
        int index = Incoming.Length;
        Array.Resize(ref _incoming, index + 1);
        _incoming[index] = trans;
    }

    private void AppendOutgoing(NFATransition trans)
    {
        int index = Outgoing.Length;
        Array.Resize(ref _outgoing, index + 1);
        _outgoing[index] = trans;
        if (trans is NFAEpsilonTransition)
        {
            EpsilonOut = true;
        }
    }

    /// <summary>
    /// Transfers edges to the target, consuming this state. Only identity comparisons remain valid.
    /// </summary>
    public void MergeInto(NFAState state)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        NFATransition[] incoming = Incoming;
        NFATransition[] outgoing = Outgoing;
        state.EnsureActive();
        if (state == this)
        {
            throw new ArgumentException("Cannot merge a state into itself.", nameof(state));
        }

        if (Value is not null)
        {
            throw new InvalidOperationException("Cannot merge an accepting state into another state.");
        }

        // Redirect self-loops first. Outgoing edges are already registered at their destinations.
        foreach (NFATransition transition in incoming)
        {
            state.AddIn(transition);
            transition.State = state;
        }

        foreach (NFATransition transition in outgoing)
        {
            state.AppendOutgoing(transition);
        }

        _incoming = null;
        _outgoing = null;
    }

    public void MatchTransitions(char ch, NFAStateQueue queue, bool initial)
    {
        foreach (NFATransition trans in Outgoing)
        {
            NFAState target = trans.State;
            if (initial && trans is NFAEpsilonTransition)
            {
                target.MatchTransitions(ch, queue, true);
            }
            else if (trans.Match(ch))
            {
                queue.AddLast(target);
                if (target.EpsilonOut)
                {
                    target.MatchEmpty(queue);
                }
            }
        }
    }

    /// <summary>Queues states reachable through epsilon transitions without advancing the input.</summary>
    public void MatchEmpty(NFAStateQueue queue)
    {
        foreach (NFATransition trans in Outgoing)
        {
            if (trans is NFAEpsilonTransition)
            {
                NFAState target = trans.State;
                queue.AddLast(target);
                if (target.EpsilonOut)
                {
                    target.MatchEmpty(queue);
                }
            }
        }
    }
}

/// <summary>Links to a target state and defines the character test for traversing the edge.</summary>
internal abstract class NFATransition
{
    protected NFATransition(NFAState state)
    {
        State = state;
    }

    internal NFAState State
    {
        get;
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            value.EnsureActive();
            field = value;
        }
    }

    public abstract bool IsAscii();

    public abstract bool Match(char ch);

    public abstract NFATransition Copy(NFAState state);
}

/// <summary>
/// Advances without reading input. The automaton follows these edges separately from character tests.
/// </summary>
internal class NFAEpsilonTransition : NFATransition
{
    public NFAEpsilonTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return false;
    }

    public override bool Match(char ch)
    {
        return false;
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFAEpsilonTransition(state);
    }
}

/// <summary>Accepts one specific character.</summary>
internal class NFACharTransition : NFATransition
{
    private readonly char _match;

    public NFACharTransition(char match, NFAState state)
        : base(state)
    {
        _match = match;
    }

    public override bool IsAscii()
    {
        return 0 <= _match && _match < 128;
    }

    public override bool Match(char ch)
    {
        return _match == ch;
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFACharTransition(_match, state);
    }
}

/// <summary>Tests membership in a possibly inverted set of characters and inclusive ranges.</summary>
internal class NFACharRangeTransition : NFATransition
{
    protected bool Inverse;
    protected bool IgnoreCase;

    private object[] _contents = Array.Empty<object>();

    public NFACharRangeTransition(
        bool inverse,
        bool ignoreCase,
        NFAState state)
        : base(state)
    {
        Inverse = inverse;
        IgnoreCase = ignoreCase;
    }

    public override bool IsAscii()
    {
        if (Inverse)
        {
            return false;
        }

        for (int i = 0; i < _contents.Length; i++)
        {
            object obj = _contents[i];
            if (obj is char)
            {
                char c = (char)obj;
                if (c < 0 || 128 <= c)
                {
                    return false;
                }
            }
            else if (obj is Range)
            {
                if (!((Range)obj).IsAscii())
                {
                    return false;
                }
            }
        }

        return true;
    }

    public void AddCharacter(char c)
    {
        if (IgnoreCase)
        {
            c = char.ToLowerInvariant(c);
        }

        AddContent(c);
    }

    public void AddRange(char min, char max)
    {
        if (IgnoreCase)
        {
            min = char.ToLowerInvariant(min);
            max = char.ToLowerInvariant(max);
        }

        AddContent(new Range(min, max));
    }

    private void AddContent(object obj)
    {
        Array.Resize(ref _contents, _contents.Length + 1);
        _contents[_contents.Length - 1] = obj;
    }

    public override bool Match(char ch)
    {
        object obj;
        char c;
        Range r;

        if (IgnoreCase)
        {
            ch = char.ToLowerInvariant(ch);
        }

        for (int i = 0; i < _contents.Length; i++)
        {
            obj = _contents[i];
            if (obj is char)
            {
                c = (char)obj;
                if (c == ch)
                {
                    return !Inverse;
                }
            }
            else if (obj is Range)
            {
                r = (Range)obj;
                if (r.Inside(ch))
                {
                    return !Inverse;
                }
            }
        }

        return Inverse;
    }

    public override NFATransition Copy(NFAState state)
    {
        var copy = new NFACharRangeTransition(Inverse, IgnoreCase, state) { _contents = _contents };
        return copy;
    }

    private class Range
    {
        private readonly char _min;
        private readonly char _max;

        public Range(char min, char max)
        {
            _min = min;
            _max = max;
        }

        public bool IsAscii()
        {
            return 0 <= _min && _min < 128 &&
                   0 <= _max && _max < 128;
        }

        public bool Inside(char c)
        {
            return _min <= c && c <= _max;
        }
    }
}

/// <summary>Matches a single character other than a line terminator.</summary>
internal class NFADotTransition : NFATransition
{
    public NFADotTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return false;
    }

    public override bool Match(char ch)
    {
        switch (ch)
        {
            case '\n':
            case '\r':
            case '\u0085':
            case '\u2028':
            case '\u2029':
                return false;
            default:
                return true;
        }
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFADotTransition(state);
    }
}

/// <summary>Matches an ASCII decimal digit.</summary>
internal class NFADigitTransition : NFATransition
{
    public NFADigitTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return true;
    }

    public override bool Match(char ch)
    {
        return '0' <= ch && ch <= '9';
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFADigitTransition(state);
    }
}

/// <summary>Matches a character outside the ASCII decimal digits.</summary>
internal class NFANonDigitTransition : NFATransition
{
    public NFANonDigitTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return false;
    }

    public override bool Match(char ch)
    {
        return ch < '0' || '9' < ch;
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFANonDigitTransition(state);
    }
}

/// <summary>Matches a character in the regular expression whitespace class.</summary>
internal class NFAWhitespaceTransition : NFATransition
{
    public NFAWhitespaceTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return true;
    }

    public override bool Match(char ch)
    {
        switch (ch)
        {
            case ' ':
            case '\t':
            case '\n':
            case '\f':
            case '\r':
            case (char)11:
                return true;
            default:
                return false;
        }
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFAWhitespaceTransition(state);
    }
}

/// <summary>Matches the complement of the regular expression whitespace class.</summary>
internal class NFANonWhitespaceTransition : NFATransition
{
    public NFANonWhitespaceTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return false;
    }

    public override bool Match(char ch)
    {
        switch (ch)
        {
            case ' ':
            case '\t':
            case '\n':
            case '\f':
            case '\r':
            case (char)11:
                return false;
            default:
                return true;
        }
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFANonWhitespaceTransition(state);
    }
}

/// <summary>Matches an ASCII letter, digit or underscore.</summary>
internal class NFAWordTransition : NFATransition
{
    public NFAWordTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return true;
    }

    public override bool Match(char ch)
    {
        return ('a' <= ch && ch <= 'z')
               || ('A' <= ch && ch <= 'Z')
               || ('0' <= ch && ch <= '9')
               || ch == '_';
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFAWordTransition(state);
    }
}

/// <summary>Matches the complement of the word character class.</summary>
internal class NFANonWordTransition : NFATransition
{
    public NFANonWordTransition(NFAState state)
        : base(state)
    {
    }

    public override bool IsAscii()
    {
        return false;
    }

    public override bool Match(char ch)
    {
        bool word = ('a' <= ch && ch <= 'z')
                    || ('A' <= ch && ch <= 'Z')
                    || ('0' <= ch && ch <= '9')
                    || ch == '_';
        return !word;
    }

    public override NFATransition Copy(NFAState state)
    {
        return new NFANonWordTransition(state);
    }
}

/// <summary>
/// Separates states for the current character from those for the next one with a movable marker. Appending
/// reclaims consumed slots before growing the array.
/// </summary>
internal class NFAStateQueue
{
    private NFAState[] _queue = new NFAState[2048];

    private int _first = 0;

    private int _last = 0;

    private int _mark = 0;

    public bool Empty => (_last <= _first);

    public bool Marked => _first == _mark;

    public void Clear()
    {
        _first = 0;
        _last = 0;
        _mark = 0;
    }

    /// <summary>Marks the current tail so that subsequent additions belong to the next input position.</summary>
    public void MarkEnd()
    {
        _mark = _last;
    }

    public NFAState? RemoveFirst()
    {
        if (_first < _last)
        {
            _first++;
            return _queue[_first - 1];
        }
        else
        {
            return null;
        }
    }

    public void AddLast(NFAState state)
    {
        if (_last >= _queue.Length)
        {
            if (_first <= 0)
            {
                Array.Resize(ref _queue, _queue.Length * 2);
            }
            else
            {
                Array.Copy(
                    _queue,
                    _first,
                    _queue,
                    0,
                    _last - _first);
                _last -= _first;
                _mark -= _first;
                _first = 0;
            }
        }

        _queue[_last++] = state;
    }
}
