// Scenarios adapted from Grammatica TestTokenizer.cs (2d1bbe9).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved. See LICENSES/Grammatica.txt.

using System;
using System.IO;
using static Flee.Test.ExpressionTests.ParsingRuntime;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class TokenizerTests
{
    private const int Keyword = 1;
    private const int Identifier = 2;
    private const int Number = 3;

    [TestCase("")]
    [TestCase(" \t\n ")]
    public void EmptyOrIgnoredInputReturnsEndOfStream(string input)
    {
        object tokenizer = CreateTokenizer(input);
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);
    }

    [TestCase(false, Identifier)]
    [TestCase(true, Keyword)]
    public void CaseModeControlsKeywordRecognitionAndPreservesSpelling(bool ignoreCase, int expected)
    {
        object tokenizer = CreateTokenizer("keyword kEyWOrd keywordx", ignoreCase);
        AssertToken(tokenizer, Keyword, "keyword");
        AssertToken(tokenizer, expected, "kEyWOrd");
        AssertToken(tokenizer, Identifier, "keywordx");
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);
    }

    [TestCase("999", "13")]
    [TestCase("REGEXP", "1(3")]
    public void InvalidPatternReportsItsName(string kind, string expression)
    {
        object tokenizer = Create("Tokenizer", new StringReader(""));
        object pattern = CreatePattern(Number, "NUMBER", kind, expression);
        Exception error = AssertParsingError(() => Invoke(tokenizer, "AddPattern", pattern, true),
            "ParserCreationException", "INVALID_TOKEN");
        Assert.That(Property(error, "Name"), Is.EqualTo("NUMBER"));
    }

    [Test]
    public void UnexpectedCharacterIsConsumedAndTheFollowingTokenRemainsReadable()
    {
        object tokenizer = CreateTokenizer("12\n  (keyword");
        AssertToken(tokenizer, Number, "12");
        Exception error = AssertParsingError(() => Invoke(tokenizer, "Next"), "ParseException", "UNEXPECTED_CHAR");
        Assert.That(Property(error, "Info"), Is.EqualTo("("));
        Assert.That(Property(error, "Line"), Is.EqualTo(2));
        Assert.That(Property(error, "Column"), Is.EqualTo(3));
        AssertToken(tokenizer, Keyword, "keyword");
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);
    }

    [Test]
    public void ResetReusesPatternsAndDiscardsOldInputAfterEofAndFailedRead()
    {
        object tokenizer = CreateTokenizer(" 12 keyword 0 ");
        AssertToken(tokenizer, Number, "12");
        AssertToken(tokenizer, Keyword, "keyword");
        AssertToken(tokenizer, Number, "0");
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);

        Invoke(tokenizer, "Reset", new StringReader("\n (unread"));
        AssertParsingError(() => Invoke(tokenizer, "Next"), "ParseException", "UNEXPECTED_CHAR");
        Invoke(tokenizer, "Reset", new StringReader(""));
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);

        Invoke(tokenizer, "Reset", new StringReader("42"));
        object token = AssertToken(tokenizer, Number, "42");
        Assert.That(Property(token, "StartLine"), Is.EqualTo(1));
        Assert.That(Property(token, "StartColumn"), Is.EqualTo(1));
        Assert.That(Invoke(tokenizer, "Next"), Is.Null);
    }

    private static object CreateTokenizer(string input, bool ignoreCase = false)
    {
        object tokenizer = Create("Tokenizer", new StringReader(input), ignoreCase);
        Invoke(tokenizer, "AddPattern", CreatePattern(Keyword, "KEYWORD", "STRING", "keyword"), true);
        Invoke(tokenizer, "AddPattern", CreatePattern(Identifier, "IDENTIFIER", "REGEXP", "[a-zA-Z]+"), true);
        Invoke(tokenizer, "AddPattern", CreatePattern(Number, "NUMBER", "REGEXP", "[0-9]+"), true);
        object whitespace = CreatePattern(4, "WHITESPACE", "REGEXP", @"[ \t\n]+");
        whitespace.GetType().GetProperty("Ignore")!.SetValue(whitespace, true);
        Invoke(tokenizer, "AddPattern", whitespace, true);
        return tokenizer;
    }

    private static object CreatePattern(int id, string name, string kind, string expression) =>
        Create("TokenPattern", id, name, Enum.Parse(ParsingType("TokenPattern+PatternType"), kind), expression);

    private static object AssertToken(object tokenizer, int id, string image)
    {
        object? token = Invoke(tokenizer, "Next");
        Assert.That(token, Is.Not.Null);
        Assert.That(Property(token!, "Id"), Is.EqualTo(id));
        Assert.That(Property(token, "Image"), Is.EqualTo(image));
        return token;
    }
}
