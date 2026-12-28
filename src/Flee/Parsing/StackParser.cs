// Garr Godfrey adapted RecursiveDescentParser into StackParser on 2021-06-10.
// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * RecursiveDescentParser.cs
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

using System.Collections;

namespace Flee.Parsing;

/// <summary>
/// Selects grammar alternatives by token look-ahead and parses nested productions on an explicit stack.
/// </summary>
internal class StackParser : Parser
{
    /// <summary>Stores the continuation of one production while a child production is parsed.</summary>
    internal class ParseState
    {
        /// <summary>Identifies the production being expanded in this frame.</summary>
        internal readonly ProductionPattern pattern;

        internal ParseState(ProductionPattern pattern)
        {
            this.pattern = pattern;
        }

        /// <summary>
        /// Indexes the candidate alternative. At the end of the list the parser checks the default branch.
        /// </summary>
        internal int altindex;

        /// <summary>Indexes the element to resume in the selected alternative.</summary>
        internal int elementindex;

        /// <summary>
        /// Counts occurrences already scheduled for the current element, including a child still on the
        /// stack.
        /// </summary>
        internal int tokenindex;

        /// <summary>Holds the partially built production until the analyzer processes its exit.</summary>
        internal Node? node;

        // ParseAlternative creates the node before processing elements or pushing children.
        internal Node CurrentNode => node!;

        /// <summary>Preserves the branch decision when a child returns and the next input token has changed.</summary>
        internal bool validnext;
    }

    public StackParser(TextReader input)
        : this(new Tokenizer(input), new Analyzer())
    {
    }

    public StackParser(
        Tokenizer tokenizer,
        Analyzer analyzer)
        : base(tokenizer, analyzer)
    {
    }

    /// <summary>Checks for empty alternatives and direct left recursion before registering a production.</summary>
    /// <exception cref="ParserCreationException">The production is empty, left recursive or invalid.</exception>
    public override void AddPattern(ProductionPattern pattern)
    {
        // Check for empty matches
        if (pattern.IsMatchingEmpty())
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PRODUCTION,
                pattern.Name,
                "zero elements can be matched (minimum is one)");
        }

        // Check for left-recusive patterns
        if (pattern.IsLeftRecursive())
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PRODUCTION,
                pattern.Name,
                "left recursive patterns are not allowed");
        }

        // Add pattern
        base.AddPattern(pattern);
    }

    /// <summary>
    /// Validates references and computes the token prefixes used to choose alternatives and repetitions.
    /// </summary>
    /// <exception cref="ParserCreationException">Invalid grammar or unresolved look-ahead conflict.</exception>
    public override void Prepare()
    {
        // Performs production pattern checks
        base.Prepare();
        SetInitialized(false);

        // Calculate production look-ahead sets
        IEnumerator e = GetPatterns().GetEnumerator();
        while (e.MoveNext())
        {
            CalculateLookAhead((ProductionPattern)e.Current);
        }

        // Set initialized flag
        SetInitialized(true);
    }

    /// <summary>Parses the start production and rejects any tokens left after it.</summary>
    protected override Node ParseStart()
    {
        Node node = ParsePatterns(StartPattern);

        Token? token = PeekToken(0);
        if (token != null)
        {
            var list = new ArrayList(1) { "<EOF>" };
            throw new ParseException(
                ParseException.ErrorType.UNEXPECTED_TOKEN,
                token.ToShortString(),
                list,
                token.StartLine,
                token.StartColumn);
        }

        return node;
    }

    private ParseState NewState(ProductionPattern pattern)
    {
        return new ParseState(pattern)
        {
            altindex = 0,
            elementindex = 0,
            tokenindex = 0,
            node = null,
            validnext = false
        };
    }

    /// <summary>
    /// Pushes a frame for each nested production and attaches its result when the parent resumes. Each parse
    /// owns its stack. The tokenizer and analyzer still belong to the parser.
    /// </summary>
    /// <param name="start">The production at the root of this parse.</param>
    /// <returns>The root node after analysis.</returns>
    private Node ParsePatterns(ProductionPattern start)
    {
        var _stack = new Stack<ParseState>();
        _stack.Push(NewState(start));

        while (true)
        {
            ParseState state = _stack.Peek();
            ProductionPattern pattern = state.pattern;
            ProductionPatternAlternative? defaultAlt = pattern.DefaultAlternative;
            ProductionPattern? nextpattern = null;
            while (state.altindex < pattern.Count)
            {
                ProductionPatternAlternative alt = pattern[state.altindex];
                if (state.validnext || (defaultAlt != alt && IsNext(alt)))
                {
                    state.validnext = true;
                    nextpattern = ParseAlternative(state, alt);
                    break;
                }
                else
                {
                    state.altindex++;
                    state.validnext = false;
                }
            }

            // check if completed pass through alt patterns. try default
            if (state.altindex >= pattern.Count)
            {
                if (!state.validnext && (defaultAlt == null || !IsNext(defaultAlt)))
                {
                    ThrowParseException(FindUnion(pattern));
                }
                else
                {
                    state.validnext = true;
                    // A resumed default branch already matched on the previous pass.
                    nextpattern = ParseAlternative(state, defaultAlt!);
                }
            }

            if (nextpattern != null)
            {
                _stack.Push(NewState(nextpattern));
            }

            // we finished current pattern, so back up to previous state.
            else
            {
                // if we have a node set, add it to the parent
                Node child = state.CurrentNode;
                _stack.Pop();
                if (_stack.Count == 0)
                {
                    // back to top, can return our result, which is top node
                    return child;
                }

                state = _stack.Peek();
                AddNode((Production)state.CurrentNode, child);
            }
        }
    }

    /// <summary>
    /// Resumes an alternative at the saved element. Creates the node on first entry and exits it after the
    /// last element.
    /// </summary>
    /// <returns>The child production to push, or <see langword="null"/> when the alternative is complete.</returns>
    private ProductionPattern? ParseAlternative(ParseState state, ProductionPatternAlternative alt)
    {
        if (state.node == null)
        {
            state.node = NewProduction(alt.Pattern);
            state.elementindex = 0;
            EnterNode(state.node);
        }

        while (state.elementindex < alt.Count)
        {
            try
            {
                ProductionPattern? pattern = ParseElement(state, alt[state.elementindex]);
                if (pattern == null)
                {
                    state.elementindex++;
                }
                else
                {
                    return pattern;
                }
            }
            catch (ParseException e)
            {
                AddError(e, true);
                NextToken();
            }
        }

        state.node = ExitNode(state.node);
        return null;
    }

    /// <summary>
    /// Consumes required occurrences before consulting look-ahead for optional ones. Saves the next
    /// repetition index before handing a production to the caller.
    /// </summary>
    private ProductionPattern? ParseElement(
        ParseState state,
        ProductionPatternElement elem)
    {
        for (int i = state.tokenindex; i < elem.MaxCount; i++)
        {
            if (i < elem.MinCount || IsNext(elem))
            {
                Node child;
                if (elem.IsToken())
                {
                    child = NextToken(elem.Id);
                    EnterNode(child);
                    AddNode((Production)state.CurrentNode, ExitNode(child));
                }
                else
                {
                    // continue from next token when we return
                    state.tokenindex = i + 1;
                    // return to start processing the new pattern at this state
                    return GetPreparedPattern(elem.Id);
                    ;
                }
            }
            else
            {
                break;
            }
        }

        //
        // we completed processing this element
        state.tokenindex = 0;
        return null;
    }

    private bool IsNext(ProductionPattern pattern)
    {
        LookAheadSet? set = pattern.LookAhead;

        if (set == null)
        {
            return false;
        }
        else
        {
            return set.IsNext(this);
        }
    }

    private bool IsNext(ProductionPatternAlternative alt)
    {
        LookAheadSet? set = alt.LookAhead;

        if (set == null)
        {
            return false;
        }
        else
        {
            return set.IsNext(this);
        }
    }

    /// <summary>
    /// Uses the prepared prefix set when available. Otherwise checks the token or referenced production
    /// directly.
    /// </summary>
    private bool IsNext(ProductionPatternElement elem)
    {
        LookAheadSet? set = elem.LookAhead;

        if (set != null)
        {
            return set.IsNext(this);
        }
        else if (elem.IsToken())
        {
            return elem.IsMatch(PeekToken(0));
        }
        else
        {
            return IsNext(GetPreparedPattern(elem.Id));
        }
    }

    /// <summary>
    /// Extends conflicting prefixes one token at a time. A shorter alternative can become the default after
    /// the more specific alternatives have been tried.
    /// </summary>
    private void CalculateLookAhead(ProductionPattern pattern)
    {
        ProductionPatternAlternative alt;
        var previous = new LookAheadSet(0);
        int length = 1;
        int i;
        var stack = new CallStack();

        // Calculate simple look-ahead
        stack.Push(pattern.Name, 1);
        var result = new LookAheadSet(1);
        var alternatives = new LookAheadSet[pattern.Count];
        for (i = 0; i < pattern.Count; i++)
        {
            alt = pattern[i];
            alternatives[i] = FindLookAhead(
                alt,
                1,
                0,
                stack,
                null);
            alt.LookAhead = alternatives[i];
            result.AddAll(alternatives[i]);
        }

        if (pattern.LookAhead == null)
        {
            pattern.LookAhead = result;
        }

        LookAheadSet conflicts = FindConflicts(pattern, 1);

        // Resolve conflicts
        while (conflicts.Size() > 0)
        {
            length++;
            stack.Clear();
            stack.Push(pattern.Name, length);
            conflicts.AddAll(previous);
            for (i = 0; i < pattern.Count; i++)
            {
                alt = pattern[i];
                if (alternatives[i].Intersects(conflicts))
                {
                    alternatives[i] = FindLookAhead(
                        alt,
                        length,
                        0,
                        stack,
                        conflicts);
                    alt.LookAhead = alternatives[i];
                }

                if (alternatives[i].Intersects(conflicts))
                {
                    if (pattern.DefaultAlternative == null)
                    {
                        pattern.DefaultAlternative = alt;
                    }
                    else if (pattern.DefaultAlternative != alt)
                    {
                        result = alternatives[i].CreateIntersection(conflicts);
                        ThrowAmbiguityException(
                            pattern.Name,
                            null,
                            result);
                    }
                }
            }

            previous = conflicts;
            conflicts = FindConflicts(pattern, length);
        }

        // Resolve conflicts inside rules
        for (i = 0; i < pattern.Count; i++)
        {
            CalculateLookAhead(pattern[i], 0);
        }
    }

    /// <summary>
    /// Compares a variable-length element with the suffix of this alternative to decide when to stop
    /// repeating it.
    /// </summary>
    private void CalculateLookAhead(
        ProductionPatternAlternative alt,
        int pos)
    {
        var previous = new LookAheadSet(0);
        int length = 1;

        // Check trivial cases
        if (pos >= alt.Count)
        {
            return;
        }

        // Check for non-optional element
        ProductionPattern pattern = alt.Pattern;
        ProductionPatternElement elem = alt[pos];
        if (elem.MinCount == elem.MaxCount)
        {
            CalculateLookAhead(alt, pos + 1);
            return;
        }

        // Calculate simple look-aheads
        LookAheadSet first = FindLookAhead(
            elem,
            1,
            new CallStack(),
            null);
        LookAheadSet follow = FindLookAhead(
            alt,
            1,
            pos + 1,
            new CallStack(),
            null);

        // Resolve conflicts
        string location = "at position " + (pos + 1);
        LookAheadSet conflicts = FindConflicts(
            pattern.Name,
            location,
            first,
            follow);
        while (conflicts.Size() > 0)
        {
            length++;
            conflicts.AddAll(previous);
            first = FindLookAhead(
                elem,
                length,
                new CallStack(),
                conflicts);
            follow = FindLookAhead(
                alt,
                length,
                pos + 1,
                new CallStack(),
                conflicts);
            first = first.CreateCombination(follow);
            elem.LookAhead = first;
            if (first.Intersects(conflicts))
            {
                first = first.CreateIntersection(conflicts);
                ThrowAmbiguityException(pattern.Name, location, first);
            }

            previous = conflicts;
            conflicts = FindConflicts(
                pattern.Name,
                location,
                first,
                follow);
        }

        // Check remaining elements
        CalculateLookAhead(alt, pos + 1);
    }

    /// <summary>
    /// Expands a production up to the requested token depth. Revisiting the same production at the same depth
    /// signals a loop that consumes no input.
    /// </summary>
    private LookAheadSet FindLookAhead(
        ProductionPattern pattern,
        int length,
        CallStack stack,
        LookAheadSet? filter)
    {
        // Check for infinite loop
        if (stack.Contains(pattern.Name, length))
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INFINITE_LOOP,
                pattern.Name,
                null);
        }

        // Find pattern look-ahead
        stack.Push(pattern.Name, length);
        var result = new LookAheadSet(length);
        for (int i = 0; i < pattern.Count; i++)
        {
            LookAheadSet temp = FindLookAhead(
                pattern[i],
                length,
                0,
                stack,
                filter);
            result.AddAll(temp);
        }

        stack.Pop();

        return result;
    }

    /// <summary>
    /// Builds prefixes from the given position in the alternative. A filter restricts further expansion to
    /// unresolved prefixes.
    /// </summary>
    private LookAheadSet FindLookAhead(
        ProductionPatternAlternative alt,
        int length,
        int pos,
        CallStack stack,
        LookAheadSet? filter)
    {
        LookAheadSet follow;
        // Check trivial cases
        if (length <= 0 || pos >= alt.Count)
        {
            return new LookAheadSet(0);
        }

        // Find look-ahead for this element
        LookAheadSet first = FindLookAhead(
            alt[pos],
            length,
            stack,
            filter);
        if (alt[pos].MinCount == 0)
        {
            first.AddEmpty();
        }

        // Find remaining look-ahead
        if (filter == null)
        {
            length -= first.GetMinLength();
            if (length > 0)
            {
                follow = FindLookAhead(
                    alt,
                    length,
                    pos + 1,
                    stack,
                    null);
                first = first.CreateCombination(follow);
            }
        }
        else if (filter.IsOverlap(first))
        {
            LookAheadSet overlaps = first.CreateOverlaps(filter);
            length -= overlaps.GetMinLength();
            filter = filter.CreateFilter(overlaps);
            follow = FindLookAhead(
                alt,
                length,
                pos + 1,
                stack,
                filter);
            first.RemoveAll(overlaps);
            first.AddAll(overlaps.CreateCombination(follow));
        }

        return first;
    }

    /// <summary>Combines successive occurrences of an element within the look-ahead limit.</summary>
    private LookAheadSet FindLookAhead(
        ProductionPatternElement elem,
        int length,
        CallStack stack,
        LookAheadSet? filter)
    {
        // Find initial element look-ahead
        LookAheadSet first = FindLookAhead(
            elem,
            length,
            0,
            stack,
            filter);
        var result = new LookAheadSet(length);
        result.AddAll(first);
        if (filter == null || !filter.IsOverlap(result))
        {
            return result;
        }

        // Handle element repetitions
        if (elem.MaxCount == int.MaxValue)
        {
            first = first.CreateRepetitive();
        }

        int max = elem.MaxCount;
        if (length < max)
        {
            max = length;
        }

        for (int i = 1; i < max; i++)
        {
            first = first.CreateOverlaps(filter);
            if (first.Size() <= 0 || first.GetMinLength() >= length)
            {
                break;
            }

            LookAheadSet follow = FindLookAhead(
                elem,
                length,
                0,
                stack,
                filter.CreateFilter(first));
            first = first.CreateCombination(follow);
            result.AddAll(first);
        }

        return result;
    }

    /// <summary>Expands one occurrence of a token or referenced production.</summary>
    private LookAheadSet FindLookAhead(
        ProductionPatternElement elem,
        int length,
        int dummy,
        CallStack stack,
        LookAheadSet? filter)
    {
        LookAheadSet result;

        if (elem.IsToken())
        {
            result = new LookAheadSet(length);
            result.Add(elem.Id);
        }
        else
        {
            ProductionPattern pattern = GetPreparedPattern(elem.Id);
            result = FindLookAhead(
                pattern,
                length,
                stack,
                filter);
            if (stack.Contains(pattern.Name))
            {
                result = result.CreateRepetitive();
            }
        }

        return result;
    }

    /// <summary>Collects token sequences shared by pairs of alternatives.</summary>
    private LookAheadSet FindConflicts(
        ProductionPattern pattern,
        int maxLength)
    {
        var result = new LookAheadSet(maxLength);
        for (int i = 0; i < pattern.Count; i++)
        {
            LookAheadSet set1 = pattern[i].CalculatedLookAhead;
            for (int j = 0; j < i; j++)
            {
                LookAheadSet set2 = pattern[j].CalculatedLookAhead;
                result.AddAll(set1.CreateIntersection(set2));
            }
        }

        if (result.IsRepetitive())
        {
            ThrowAmbiguityException(pattern.Name, null, result);
        }

        return result;
    }

    /// <summary>
    /// Rejects conflicts that can repeat indefinitely and returns those that longer look-ahead may resolve.
    /// </summary>
    private LookAheadSet FindConflicts(
        string pattern,
        string location,
        LookAheadSet set1,
        LookAheadSet set2)
    {
        LookAheadSet result = set1.CreateIntersection(set2);
        if (result.IsRepetitive())
        {
            ThrowAmbiguityException(pattern, location, result);
        }

        return result;
    }

    private LookAheadSet FindUnion(ProductionPattern pattern)
    {
        LookAheadSet result;
        int length = 0;
        int i;

        for (i = 0; i < pattern.Count; i++)
        {
            result = pattern[i].CalculatedLookAhead;
            if (result.GetMaxLength() > length)
            {
                length = result.GetMaxLength();
            }
        }

        result = new LookAheadSet(length);
        for (i = 0; i < pattern.Count; i++)
        {
            result.AddAll(pattern[i].CalculatedLookAhead);
        }

        return result;
    }

    private void ThrowParseException(LookAheadSet set)
    {
        var list = new ArrayList();

        // Read tokens until mismatch
        while (set.IsNext(this, 1))
        {
            set = set.CreateNextSet(NextToken().Id);
        }

        // Find next token descriptions
        int[] initials = set.GetInitialTokens();
        for (int i = 0; i < initials.Length; i++)
        {
            list.Add(GetTokenDescription(initials[i]));
        }

        // Create exception
        Token token = NextToken();
        throw new ParseException(
            ParseException.ErrorType.UNEXPECTED_TOKEN,
            token.ToShortString(),
            list,
            token.StartLine,
            token.StartColumn);
    }

    private void ThrowAmbiguityException(
        string pattern,
        string? location,
        LookAheadSet set)
    {
        var list = new ArrayList();

        // Find next token descriptions
        int[] initials = set.GetInitialTokens();
        for (int i = 0; i < initials.Length; i++)
        {
            list.Add(GetTokenDescription(initials[i]));
        }

        // Create exception
        throw new ParserCreationException(
            ParserCreationException.ErrorType.INHERENT_AMBIGUITY,
            pattern,
            location,
            list);
    }

    /// <summary>
    /// Tracks production names and remaining token depths during grammar preparation, independently of the
    /// parse stack.
    /// </summary>
    private class CallStack
    {
        private readonly List<string> _nameStack = new List<string>();
        private readonly List<int> _valueStack = new List<int>();

        public bool Contains(string name)
        {
            return _nameStack.Contains(name);
        }

        public bool Contains(string name, int value)
        {
            for (int i = 0; i < _nameStack.Count; i++)
            {
                if (_nameStack[i].Equals(name)
                    && _valueStack[i].Equals(value))
                {
                    return true;
                }
            }

            return false;
        }

        public void Clear()
        {
            _nameStack.Clear();
            _valueStack.Clear();
        }

        public void Push(string name, int value)
        {
            _nameStack.Add(name);
            _valueStack.Add(value);
        }

        public void Pop()
        {
            if (_nameStack.Count > 0)
            {
                _nameStack.RemoveAt(_nameStack.Count - 1);
                _valueStack.RemoveAt(_valueStack.Count - 1);
            }
        }
    }
}
