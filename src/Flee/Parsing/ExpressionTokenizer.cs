// Original Flee notice from Lib/Parsing/ExpressionTokenizer.vb
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public License
// as published by the Free Software Foundation; either version 2.1
// of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free
// Software Foundation, Inc., 59 Temple Place, Suite 330, Boston,
// MA 02111-1307, USA.
//
// Copyright (c) 2007 Eugene Ciloci

// C# port in mparlak/Flee (2017-04-10). See NOTICE.md for changes in this fork.

using Flee.PublicTypes;

namespace Flee.Parsing;

// Capture only the settings baked into token patterns, without retaining their owning context.
internal readonly struct ExpressionTokenizerOptions
{
    internal ExpressionTokenizerOptions(ExpressionParserOptions options)
    {
        DecimalSeparator = options.DecimalSeparator;
        FunctionArgumentSeparator = options.FunctionArgumentSeparator;
        RequireDigitsBeforeDecimalPoint = options.RequireDigitsBeforeDecimalPoint;
    }

    internal char DecimalSeparator { get; }
    internal char FunctionArgumentSeparator { get; }
    internal bool RequireDigitsBeforeDecimalPoint { get; }
}

/// <summary>
/// A character stream tokenizer.
/// </summary>
internal class ExpressionTokenizer : Tokenizer
{
    public ExpressionTokenizer(TextReader input, ExpressionTokenizerOptions options)
        : base(input, true)
    {
        CreatePatterns(options);
    }

    private void CreatePatterns(ExpressionTokenizerOptions options)
    {
        TokenPattern pattern;

        pattern = new TokenPattern(
            (int)ExpressionConstants.ADD,
            "ADD",
            TokenPattern.PatternType.STRING,
            "+");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.SUB,
            "SUB",
            TokenPattern.PatternType.STRING,
            "-");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.MUL,
            "MUL",
            TokenPattern.PatternType.STRING,
            "*");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.DIV,
            "DIV",
            TokenPattern.PatternType.STRING,
            "/");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.POWER,
            "POWER",
            TokenPattern.PatternType.STRING,
            "^");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.MOD,
            "MOD",
            TokenPattern.PatternType.STRING,
            "%");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.LEFT_PAREN,
            "LEFT_PAREN",
            TokenPattern.PatternType.STRING,
            "(");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.RIGHT_PAREN,
            "RIGHT_PAREN",
            TokenPattern.PatternType.STRING,
            ")");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.LEFT_BRACE,
            "LEFT_BRACE",
            TokenPattern.PatternType.STRING,
            "[");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.RIGHT_BRACE,
            "RIGHT_BRACE",
            TokenPattern.PatternType.STRING,
            "]");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.EQ,
            "EQ",
            TokenPattern.PatternType.STRING,
            "=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.LT,
            "LT",
            TokenPattern.PatternType.STRING,
            "<");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.GT,
            "GT",
            TokenPattern.PatternType.STRING,
            ">");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.LTE,
            "LTE",
            TokenPattern.PatternType.STRING,
            "<=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.GTE,
            "GTE",
            TokenPattern.PatternType.STRING,
            ">=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.NE,
            "NE",
            TokenPattern.PatternType.STRING,
            "<>");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.AND,
            "AND",
            TokenPattern.PatternType.STRING,
            "AND");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.OR,
            "OR",
            TokenPattern.PatternType.STRING,
            "OR");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.XOR,
            "XOR",
            TokenPattern.PatternType.STRING,
            "XOR");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.NOT,
            "NOT",
            TokenPattern.PatternType.STRING,
            "NOT");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.IN,
            "IN",
            TokenPattern.PatternType.STRING,
            "in");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.DOT,
            "DOT",
            TokenPattern.PatternType.STRING,
            ".");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.ARGUMENT_SEPARATOR,
            "ARGUMENT_SEPARATOR",
            TokenPattern.PatternType.STRING,
            options.FunctionArgumentSeparator.ToString());
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.ARRAY_BRACES,
            "ARRAY_BRACES",
            TokenPattern.PatternType.STRING,
            "[]");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.LEFT_SHIFT,
            "LEFT_SHIFT",
            TokenPattern.PatternType.STRING,
            "<<");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.RIGHT_SHIFT,
            "RIGHT_SHIFT",
            TokenPattern.PatternType.STRING,
            ">>");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.WHITESPACE,
            "WHITESPACE",
            TokenPattern.PatternType.REGEXP,
            "\\s+");
        pattern.Ignore = true;
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.INTEGER,
            "INTEGER",
            TokenPattern.PatternType.REGEXP,
            "\\d+(u|l|ul|lu|f|m)?");
        AddPattern(pattern);

        char digitsBefore = options.RequireDigitsBeforeDecimalPoint ? '+' : '*';
        pattern = new TokenPattern(
            (int)ExpressionConstants.REAL,
            "REAL",
            TokenPattern.PatternType.REGEXP,
            string.Format("\\d{0}\\{1}\\d+([e][+-]\\d{{1,3}})?(d|f|m)?", digitsBefore, options.DecimalSeparator));
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            (int)ExpressionConstants.STRING_LITERAL,
            "STRING_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "\"([^\"\\r\\n\\\\]|\\\\u[0-9a-f]{4}|\\\\[\\\\\"'trn])*\"");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            (int)ExpressionConstants.CHAR_LITERAL,
            "CHAR_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "'([^'\\r\\n\\\\]|\\\\u[0-9a-f]{4}|\\\\[\\\\\"'trn])'");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            (int)ExpressionConstants.TRUE,
            "TRUE",
            TokenPattern.PatternType.STRING,
            "True");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.FALSE,
            "FALSE",
            TokenPattern.PatternType.STRING,
            "False");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.IDENTIFIER,
            "IDENTIFIER",
            TokenPattern.PatternType.REGEXP,
            "[a-z_]\\w*");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.HEX_LITERAL,
            "HEX_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "0x[0-9a-f]+(u|l|ul|lu)?");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.NULL_LITERAL,
            "NULL_LITERAL",
            TokenPattern.PatternType.STRING,
            "null");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.TIMESPAN,
            "TIMESPAN",
            TokenPattern.PatternType.REGEXP,
            "##(\\d+\\.)?\\d{2}:\\d{2}(:\\d{2}(\\.\\d{1,7})?)?#");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            (int)ExpressionConstants.DATETIME,
            "DATETIME",
            TokenPattern.PatternType.REGEXP,
            "#[^#]+#");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.IF,
            "IF",
            TokenPattern.PatternType.STRING,
            "if");
        AddPattern(pattern);

        pattern = new TokenPattern(
            (int)ExpressionConstants.CAST,
            "CAST",
            TokenPattern.PatternType.STRING,
            "cast");
        AddPattern(pattern);
    }
}
