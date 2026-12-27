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
        var pattern = default(TokenPattern);
        var customPattern = default(CustomTokenPattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.ADD),
            "ADD",
            TokenPattern.PatternType.STRING,
            "+");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.SUB),
            "SUB",
            TokenPattern.PatternType.STRING,
            "-");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.MUL),
            "MUL",
            TokenPattern.PatternType.STRING,
            "*");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.DIV),
            "DIV",
            TokenPattern.PatternType.STRING,
            "/");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.POWER),
            "POWER",
            TokenPattern.PatternType.STRING,
            "^");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.MOD),
            "MOD",
            TokenPattern.PatternType.STRING,
            "%");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.LEFT_PAREN),
            "LEFT_PAREN",
            TokenPattern.PatternType.STRING,
            "(");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.RIGHT_PAREN),
            "RIGHT_PAREN",
            TokenPattern.PatternType.STRING,
            ")");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.LEFT_BRACE),
            "LEFT_BRACE",
            TokenPattern.PatternType.STRING,
            "[");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.RIGHT_BRACE),
            "RIGHT_BRACE",
            TokenPattern.PatternType.STRING,
            "]");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.EQ),
            "EQ",
            TokenPattern.PatternType.STRING,
            "=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.LT),
            "LT",
            TokenPattern.PatternType.STRING,
            "<");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.GT),
            "GT",
            TokenPattern.PatternType.STRING,
            ">");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.LTE),
            "LTE",
            TokenPattern.PatternType.STRING,
            "<=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.GTE),
            "GTE",
            TokenPattern.PatternType.STRING,
            ">=");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.NE),
            "NE",
            TokenPattern.PatternType.STRING,
            "<>");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.AND),
            "AND",
            TokenPattern.PatternType.STRING,
            "AND");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.OR),
            "OR",
            TokenPattern.PatternType.STRING,
            "OR");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.XOR),
            "XOR",
            TokenPattern.PatternType.STRING,
            "XOR");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.NOT),
            "NOT",
            TokenPattern.PatternType.STRING,
            "NOT");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.IN),
            "IN",
            TokenPattern.PatternType.STRING,
            "in");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.DOT),
            "DOT",
            TokenPattern.PatternType.STRING,
            ".");
        AddPattern(pattern);

        customPattern = new ArgumentSeparatorPattern(
            Convert.ToInt32(ExpressionConstants.ARGUMENT_SEPARATOR),
            "ARGUMENT_SEPARATOR",
            TokenPattern.PatternType.STRING,
            ",");
        customPattern.Initialize(
            Convert.ToInt32(ExpressionConstants.ARGUMENT_SEPARATOR),
            "ARGUMENT_SEPARATOR",
            TokenPattern.PatternType.STRING,
            ",",
            options);
        AddPattern(customPattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.ARRAY_BRACES),
            "ARRAY_BRACES",
            TokenPattern.PatternType.STRING,
            "[]");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.LEFT_SHIFT),
            "LEFT_SHIFT",
            TokenPattern.PatternType.STRING,
            "<<");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.RIGHT_SHIFT),
            "RIGHT_SHIFT",
            TokenPattern.PatternType.STRING,
            ">>");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.WHITESPACE),
            "WHITESPACE",
            TokenPattern.PatternType.REGEXP,
            "\\s+");
        pattern.Ignore = true;
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.INTEGER),
            "INTEGER",
            TokenPattern.PatternType.REGEXP,
            "\\d+(u|l|ul|lu|f|m)?");
        AddPattern(pattern);

        customPattern = new RealPattern(
            Convert.ToInt32(ExpressionConstants.REAL),
            "REAL",
            TokenPattern.PatternType.REGEXP,
            "\\d{0}\\{1}\\d+([e][+-]\\d{{1,3}})?(d|f|m)?");
        customPattern.Initialize(
            Convert.ToInt32(ExpressionConstants.REAL),
            "REAL",
            TokenPattern.PatternType.REGEXP,
            "\\d{0}\\{1}\\d+([e][+-]\\d{{1,3}})?(d|f|m)?",
            options);
        AddPattern(customPattern, false);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.STRING_LITERAL),
            "STRING_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "\"([^\"\\r\\n\\\\]|\\\\u[0-9a-f]{4}|\\\\[\\\\\"'trn])*\"");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.CHAR_LITERAL),
            "CHAR_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "'([^'\\r\\n\\\\]|\\\\u[0-9a-f]{4}|\\\\[\\\\\"'trn])'");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.TRUE),
            "TRUE",
            TokenPattern.PatternType.STRING,
            "True");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.FALSE),
            "FALSE",
            TokenPattern.PatternType.STRING,
            "False");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.IDENTIFIER),
            "IDENTIFIER",
            TokenPattern.PatternType.REGEXP,
            "[a-z_]\\w*");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.HEX_LITERAL),
            "HEX_LITERAL",
            TokenPattern.PatternType.REGEXP,
            "0x[0-9a-f]+(u|l|ul|lu)?");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.NULL_LITERAL),
            "NULL_LITERAL",
            TokenPattern.PatternType.STRING,
            "null");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.TIMESPAN),
            "TIMESPAN",
            TokenPattern.PatternType.REGEXP,
            "##(\\d+\\.)?\\d{2}:\\d{2}(:\\d{2}(\\.\\d{1,7})?)?#");
        AddPattern(pattern, false);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.DATETIME),
            "DATETIME",
            TokenPattern.PatternType.REGEXP,
            "#[^#]+#");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.IF),
            "IF",
            TokenPattern.PatternType.STRING,
            "if");
        AddPattern(pattern);

        pattern = new TokenPattern(
            Convert.ToInt32(ExpressionConstants.CAST),
            "CAST",
            TokenPattern.PatternType.STRING,
            "cast");
        AddPattern(pattern);
    }
}
