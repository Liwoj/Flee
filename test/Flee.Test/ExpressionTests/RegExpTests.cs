// Scenarios adapted from Grammatica TestRegExp.cs (2d1bbe9).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved. See LICENSES/Grammatica.txt.

using System;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class RegExpTests
{
    // Use Grammatica directly to bypass the tokenizer NFA and the .NET Regex fallback.
    private static readonly Assembly FleeAssembly = typeof(ExpressionContext).Assembly;
    private static readonly Type RegExpType = FleeAssembly.GetType("Flee.Parsing.RegExp", true)!;
    private static readonly Type ErrorType = FleeAssembly.GetType("Flee.Parsing.RegExpException", true)!;
    private static readonly MethodInfo Matcher = RegExpType.GetMethod("Matcher", new[] { typeof(string) })!;

    [TestCase("")]
    [TestCase("*")]
    [TestCase("(")]
    [TestCase(")")]
    [TestCase("[ab")]
    [TestCase("a{0}")]
    [TestCase("a{3,2}")]
    [TestCase("^")]
    [TestCase("$")]
    [TestCase(@"\b")]
    [TestCase(@"\0")]
    [TestCase(@"\08")]
    [TestCase(@"\043")]
    [TestCase(@"\x1")]
    [TestCase(@"\x1g")]
    [TestCase(@"\u111")]
    [TestCase(@"\u111g")]
    public void InvalidPatternIsRejectedDuringConstruction(string pattern)
    {
        Assert.That(() => Activator.CreateInstance(RegExpType, pattern),
            Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf(ErrorType));
    }

    [TestCase(@"\.\*\+\?\\", ".*?\\", null)]
    [TestCase(@"\.\*\+\?\\", ".*+?\\", ".*+?\\")]
    [TestCase(@"\t\n\r\f\a\e", "\t\n\r\f\a\u001b", "\t\n\r\f\a\u001b")]
    [TestCase(@"\01174", "O4", "O4")]
    [TestCase(@"\x41\u03A9", "AΩ!", "AΩ")]
    [TestCase(@"\d+\D+", "123abc4", "123abc")]
    [TestCase(@"\s+\S+", " \tword ", " \tword")]
    [TestCase(@"\s", "\v", "\v")]
    [TestCase(@"\S", "\v", null)]
    [TestCase(@"\w+", "a_9é", "a_9")]
    [TestCase(@"\W+", "é!a", "é!")]
    [TestCase("[A-Za-z]+", "aZ9", "aZ")]
    [TestCase("[^a-z]+", "9Zb", "9Z")]
    [TestCase("[^ab]", "abc", null)]
    [TestCase("[.]", "a", null)]
    [TestCase("[.]", ".", ".")]
    [TestCase(".+", "ab\ncd", "ab")]
    [TestCase(".+", "\r", null)]
    [TestCase(".+", "\u0085", null)]
    [TestCase(".+", "\u2028", null)]
    [TestCase(".+", "\u2029", null)]
    public void EscapesAndCharacterSetsMatchOnlyTheExpectedPrefix(string pattern, string input, string? expected)
    {
        AssertMatch(CreateMatcher(pattern, input), expected);
    }

    [TestCase("a|ab", "abc", "ab")]
    [TestCase("aa|b", "ab", null)]
    [TestCase("a|bc", "ac", "a")]
    [TestCase("(a|b)c", "ac", "ac")]
    [TestCase("(a|b)c", "bc", "bc")]
    [TestCase("(a|b)c", "abc", null)]
    [TestCase("ab?c", "c", null)]
    [TestCase("(ab)?c", "c", "c")]
    public void GroupingControlsAlternationAndQuantifierScope(string pattern, string input, string? expected)
    {
        AssertMatch(CreateMatcher(pattern, input), expected);
    }

    [TestCase("a*", "bbb", "")]
    [TestCase("a+", "bbb", null)]
    [TestCase("a*?", "aaaa", "")]
    [TestCase("a{2,3}", "aaaa", "aaa")]
    [TestCase("a{2,3}?", "aaaa", "aa")]
    [TestCase("a{2,3}+", "aaaa", "aaa")]
    [TestCase("a{2,3}a", "aaa", "aaa")]
    [TestCase("a{2,3}a", "aa", null)]
    [TestCase("a{2,3}?b", "aaab", "aaab")]
    [TestCase("a{2,3}+a", "aaa", null)]
    [TestCase("a{2,3}+a", "aaaa", "aaaa")]
    [TestCase("a?a", "a", "a")]
    [TestCase("a?+a", "a", null)]
    [TestCase("a*+a", "aaaa", null)]
    [TestCase("a++a", "aaaa", null)]
    [TestCase("a{3,}?b", "aaaaab", "aaaaab")]
    [TestCase("(a+)+aa", "aaaa", "aaaa")]
    public void QuantifiersControlMatchLengthAndBacktracking(string pattern, string input, string? expected)
    {
        AssertMatch(CreateMatcher(pattern, input), expected);
    }

    [TestCase("a*aa", "a", "aaaa")]
    [TestCase("a*?b", "aaa", "aaaaab")]
    public void ResetReusesMatcherAcrossFailedAndSuccessfulMatches(string pattern, string invalid, string valid)
    {
        object matcher = CreateMatcher(pattern, invalid);
        MethodInfo reset = matcher.GetType().GetMethod("Reset", new[] { typeof(string) })!;
        AssertMatch(matcher, null);
        reset.Invoke(matcher, new object[] { valid });
        AssertMatch(matcher, valid);
        reset.Invoke(matcher, new object[] { invalid });
        AssertMatch(matcher, null);
    }

    private static object CreateMatcher(string pattern, string input)
    {
        object expression = Activator.CreateInstance(RegExpType, pattern)!;
        return Matcher.Invoke(expression, new object[] { input })!;
    }

    private static void AssertMatch(object matcher, string? expected)
    {
        // A zero-length match and a failed match both render as an empty string.
        object? matched = matcher.GetType().GetMethod("MatchFromBeginning")!.Invoke(matcher, null);
        Assert.That(matched, Is.EqualTo(expected != null));
        Assert.That(matcher.ToString(), Is.EqualTo(expected ?? ""));
    }
}
