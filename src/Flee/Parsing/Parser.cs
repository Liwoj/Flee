// Original Grammatica notice from the LGPL edition. See NOTICE.md for source history.
/*
 * Parser.cs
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
using System.Text;

namespace Flee.Parsing;

/// <summary>Provides token handling and the common interface for parsers.</summary>
internal abstract class Parser
{
    private bool _initialized;
    private readonly Tokenizer _tokenizer;
    private readonly Analyzer _analyzer;
    private readonly List<ProductionPattern> _patterns = new List<ProductionPattern>();
    private readonly Hashtable _patternIds = new Hashtable();
    private readonly List<Token> _tokens = new List<Token>();
    private ParserLogException _errorLog = new ParserLogException();
    /// <summary>
    /// A value of -1 enables analysis. Recovery suppresses analyzer callbacks for the rest of the parse.
    /// Three successful token matches allow another diagnostic.
    /// </summary>
    private int _errorRecovery = -1;

    protected Parser(Tokenizer tokenizer, Analyzer analyzer)
    {
        _tokenizer = tokenizer;
        _analyzer = analyzer;
    }

    public Tokenizer Tokenizer => _tokenizer;

    public Analyzer Analyzer => _analyzer;

    internal void SetInitialized(bool initialized)
    {
        _initialized = initialized;
    }

    /// <summary>
    /// Registers a production by ID and invalidates preparation. The first production is the start rule.
    /// </summary>
    /// <exception cref="ParserCreationException">Missing alternatives or duplicate production ID.</exception>
    public virtual void AddPattern(ProductionPattern pattern)
    {
        if (pattern.Count <= 0)
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PRODUCTION,
                pattern.Name,
                "no production alternatives are present (must have at " +
                "least one)");
        }

        if (_patternIds.ContainsKey(pattern.Id))
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PRODUCTION,
                pattern.Name,
                "another pattern with the same id (" + pattern.Id +
                ") has already been added");
        }

        _patterns.Add(pattern);
        _patternIds.Add(pattern.Id, pattern);
        SetInitialized(false);
    }

    /// <summary>
    /// Checks production references after registration so that rules may refer to later declarations.
    /// </summary>
    /// <exception cref="ParserCreationException">The grammar is empty or references an unknown production.</exception>
    public virtual void Prepare()
    {
        if (_patterns.Count <= 0)
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PARSER,
                "no production patterns have been added");
        }

        for (int i = 0; i < _patterns.Count; i++)
        {
            CheckPattern(_patterns[i]);
        }

        SetInitialized(true);
    }

    private void CheckPattern(ProductionPattern pattern)
    {
        for (int i = 0; i < pattern.Count; i++)
        {
            CheckAlternative(pattern.Name, pattern[i]);
        }
    }

    private void CheckAlternative(
        string name,
        ProductionPatternAlternative alt)
    {
        for (int i = 0; i < alt.Count; i++)
        {
            CheckElement(name, alt[i]);
        }
    }

    private void CheckElement(
        string name,
        ProductionPatternElement elem)
    {
        if (elem.IsProduction() && GetPattern(elem.Id) == null)
        {
            throw new ParserCreationException(
                ParserCreationException.ErrorType.INVALID_PRODUCTION,
                name,
                "an undefined production pattern id (" + elem.Id +
                ") is referenced");
        }
    }

    /// <summary>Switches the tokenizer to new input and resets the analyzer while retaining the grammar.</summary>
    public void Reset(TextReader input)
    {
        _tokenizer.Reset(input);
        _analyzer.Reset();
    }

    /// <summary>
    /// Prepares the grammar if necessary, clears buffered tokens and diagnostics, and parses one input.
    /// </summary>
    /// <returns>The root of the analyzed parse tree.</returns>
    /// <exception cref="ParserCreationException">Grammar preparation failed.</exception>
    /// <exception cref="ParserLogException">Tokenization, parsing or analysis reported errors.</exception>
    public Node Parse()
    {
        Node? root = null;

        // Initialize parser
        if (!_initialized)
        {
            Prepare();
        }

        _tokens.Clear();
        _errorLog = new ParserLogException();
        _errorRecovery = -1;

        // Parse input
        try
        {
            root = ParseStart();
        }
        catch (ParseException e)
        {
            AddError(e, true);
        }

        // Check for errors
        if (_errorLog.Count > 0)
        {
            throw _errorLog;
        }

        // A failed ParseStart always leaves an error in the log above.
        return root!;
    }

    protected abstract Node ParseStart();

    protected virtual Production NewProduction(ProductionPattern pattern)
    {
        return _analyzer.NewProduction(pattern);
    }

    /// <summary>Records a diagnostic unless recovery is already suppressing related errors.</summary>
    /// <param name="e">The error reported by the tokenizer, parser or analyzer.</param>
    /// <param name="recovery">Whether to start or restart the recovery countdown.</param>
    internal void AddError(ParseException e, bool recovery)
    {
        if (_errorRecovery <= 0)
        {
            _errorLog.AddError(e);
        }

        if (recovery)
        {
            _errorRecovery = 3;
        }
    }

    internal ProductionPattern? GetPattern(int id)
    {
        return (ProductionPattern?)_patternIds[id];
    }

    // Prepare checks every production reference before look-ahead and parsing.
    internal ProductionPattern GetPreparedPattern(int id) => GetPattern(id)!;

    // Prepare rejects grammars without a start pattern.
    internal ProductionPattern StartPattern => GetStartPattern()!;

    internal ProductionPattern? GetStartPattern()
    {
        if (_patterns.Count <= 0)
        {
            return null;
        }
        else
        {
            return _patterns[0];
        }
    }

    internal ICollection GetPatterns()
    {
        return _patterns;
    }

    /// <summary>
    /// Invokes the analyzer for visible nodes while analysis is active. Callback errors enter the diagnostic
    /// log.
    /// </summary>
    internal void EnterNode(Node node)
    {
        if (!node.IsHidden() && _errorRecovery < 0)
        {
            try
            {
                _analyzer.Enter(node);
            }
            catch (ParseException e)
            {
                AddError(e, false);
            }
        }
    }

    /// <summary>Returns the analyzed node, retaining the original if the analyzer reports a parse error.</summary>
    internal Node ExitNode(Node node)
    {
        if (!node.IsHidden() && _errorRecovery < 0)
        {
            try
            {
                return _analyzer.Exit(node);
            }
            catch (ParseException e)
            {
                AddError(e, false);
            }
        }

        return node;
    }

    /// <summary>
    /// Collects children of synthetic productions and passes them directly to the nearest visible parent
    /// during analysis.
    /// </summary>
    internal void AddNode(Production node, Node child)
    {
        if (_errorRecovery >= 0)
        {
            // Do nothing
        }
        else if (node.IsHidden())
        {
            node.AddChild(child);
        }
        else if (child != null && child.IsHidden())
        {
            for (int i = 0; i < child.Count; i++)
            {
                AddNode(node, child.GetExistingChild(i));
            }
        }
        else
        {
            try
            {
                _analyzer.Child(node, child);
            }
            catch (ParseException e)
            {
                AddError(e, false);
            }
        }
    }

    /// <summary>Consumes one token, reporting unexpected end of input if none remains.</summary>
    internal Token NextToken()
    {
        Token? token = PeekToken(0);

        if (token != null)
        {
            _tokens.RemoveAt(0);
            return token;
        }
        else
        {
            throw new ParseException(
                ParseException.ErrorType.UNEXPECTED_EOF,
                null,
                _tokenizer.GetCurrentLine(),
                _tokenizer.GetCurrentColumn());
        }
    }

    /// <summary>Consumes the next token and checks its ID. A successful match advances error recovery.</summary>
    internal Token NextToken(int id)
    {
        Token token = NextToken();

        if (token.Id == id)
        {
            if (_errorRecovery > 0)
            {
                _errorRecovery--;
            }

            return token;
        }
        else
        {
            var list = new ArrayList(1) { _tokenizer.GetPatternDescription(id) };
            throw new ParseException(
                ParseException.ErrorType.UNEXPECTED_TOKEN,
                token.ToShortString(),
                list,
                token.StartLine,
                token.StartColumn);
        }
    }

    /// <summary>Buffers enough tokens to inspect the requested zero-based offset without consuming them.</summary>
    /// <returns>The requested token, or <see langword="null"/> beyond the input.</returns>
    internal Token? PeekToken(int steps)
    {
        while (steps >= _tokens.Count)
        {
            try
            {
                Token? token = _tokenizer.Next();
                if (token == null)
                {
                    return null;
                }
                else
                {
                    _tokens.Add(token);
                }
            }
            catch (ParseException e)
            {
                AddError(e, true);
            }
        }

        return _tokens[steps];
    }

    /// <summary>
    /// Describes the registered grammar without preparing it. Prepared alternatives can include multi-token
    /// prefixes.
    /// </summary>
    public override string ToString()
    {
        var buffer = new StringBuilder();

        for (int i = 0; i < _patterns.Count; i++)
        {
            buffer.Append(ToString(_patterns[i]));
            buffer.Append("\n");
        }

        return buffer.ToString();
    }

    private string ToString(ProductionPattern prod)
    {
        var buffer = new StringBuilder();
        var indent = new StringBuilder();
        int i;

        buffer.Append(prod.Name);
        buffer.Append(" (");
        buffer.Append(prod.Id);
        buffer.Append(") ");
        for (i = 0; i < buffer.Length; i++)
        {
            indent.Append(" ");
        }

        buffer.Append("= ");
        indent.Append("| ");
        for (i = 0; i < prod.Count; i++)
        {
            if (i > 0)
            {
                buffer.Append(indent);
            }

            buffer.Append(ToString(prod[i]));
            buffer.Append("\n");
        }

        for (i = 0; i < prod.Count; i++)
        {
            LookAheadSet? set = prod[i].LookAhead;
            if (set != null && set.GetMaxLength() > 1)
            {
                buffer.Append("Using ");
                buffer.Append(set.GetMaxLength());
                buffer.Append(" token look-ahead for alternative ");
                buffer.Append(i + 1);
                buffer.Append(": ");
                buffer.Append(set.ToString(_tokenizer));
                buffer.Append("\n");
            }
        }

        return buffer.ToString();
    }

    private string ToString(ProductionPatternAlternative alt)
    {
        var buffer = new StringBuilder();

        for (int i = 0; i < alt.Count; i++)
        {
            if (i > 0)
            {
                buffer.Append(" ");
            }

            buffer.Append(ToString(alt[i]));
        }

        return buffer.ToString();
    }

    private string ToString(ProductionPatternElement elem)
    {
        var buffer = new StringBuilder();
        int min = elem.MinCount;
        int max = elem.MaxCount;

        if (min == 0 && max == 1)
        {
            buffer.Append("[");
        }

        if (elem.IsToken())
        {
            buffer.Append(GetTokenDescription(elem.Id));
        }
        else
        {
            buffer.Append(GetPattern(elem.Id)?.Name ?? $"<undefined production {elem.Id}>");
        }

        if (min == 0 && max == 1)
        {
            buffer.Append("]");
        }
        else if (min == 0 && max == int.MaxValue)
        {
            buffer.Append("*");
        }
        else if (min == 1 && max == int.MaxValue)
        {
            buffer.Append("+");
        }
        else if (min != 1 || max != 1)
        {
            buffer.Append("{");
            buffer.Append(min);
            buffer.Append(",");
            buffer.Append(max);
            buffer.Append("}");
        }

        return buffer.ToString();
    }

    internal string? GetTokenDescription(int token)
    {
        return _tokenizer.GetPatternDescription(token);
    }
}
