// Scenarios adapted from Grammatica TestRecursiveDescentParser.cs (2d1bbe9).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved. See LICENSES/Grammatica.txt.

using System;
using System.Reflection;
using Flee.PublicTypes;
using static Flee.Test.ExpressionTests.ParsingRuntime;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class StackParserTests
{
    private const int Root = 100;
    private const int Left = 200;
    private const int Right = 300;
    private const int A = 1;
    private const int B = 2;
    private const int C = 3;

    [TestCase("Parser")]
    [TestCase("IdentifierParser")]
    public void GrammarTailsDoNotCompeteWithEnclosingProductions(string property)
    {
        var context = new ExpressionContext();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object parser = typeof(ExpressionContext).GetProperty(property, flags)!.GetValue(context)!;
        Assert.That(GrammarTailConflicts.Find(parser), Is.Empty);
    }

    [Test]
    public void GuardDetectsOptionalTokenRequiredByParent()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left), Token(B)));
        Add(parser, Left, Alt(Token(A), Token(B, 0)));

        Assert.That(GrammarTailConflicts.Find(parser),
            Is.EqualTo(new[] { "Left alternative 1, element 2: \"b\" (2)" }));
    }

    [Test]
    public void GuardFollowsIndirectCallsAndSkipsOptionalSuffixes()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left), Token(B)));
        Add(parser, Left, Alt(Production(Right)));
        Add(parser, Right, Alt(Token(A), Token(B, 0, -1), Token(C, 0)));

        Assert.That(GrammarTailConflicts.Find(parser),
            Is.EqualTo(new[] { "Right alternative 1, element 2: \"b\" (2)" }));
    }

    [Test]
    public void GuardChecksTheNextOccurrenceOfARepeatedProduction()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left, 1, -1)));
        Add(parser, Left, Alt(Token(A), Token(A, 0)));

        Assert.That(GrammarTailConflicts.Find(parser),
            Is.EqualTo(new[] { "Left alternative 1, element 2: \"a\" (1)" }));
    }

    [Test]
    public void RequiredSuffixSeparatesAnOptionalTokenFromItsCaller()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left), Token(B)));
        Add(parser, Left, Alt(Token(A), Token(B, 0), Token(C)));

        Assert.That(GrammarTailConflicts.Find(parser), Is.Empty);
    }

    [Test]
    public void ParserRequiresAtLeastOneProduction()
    {
        AssertRejected(CreateParser(), "INVALID_PARSER");
    }

    [Test]
    public void ProductionRequiresAtLeastOneAlternative()
    {
        AssertInvalidProduction(CreateParser(), Pattern(Root));
    }

    [Test]
    public void OneNullableAlternativeInvalidatesTheEntireProduction()
    {
        AssertInvalidProduction(CreateParser(), Pattern(Root, Alt(Token(A)), Alt(Token(B, 0))));
    }

    [Test]
    public void OptionalSelfReferenceBeforeRequiredTokenIsLeftRecursive()
    {
        AssertInvalidProduction(CreateParser(), Pattern(Root, Alt(Production(Root, 0), Token(A))));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ProductionIdsMustBeUnique(bool sameInstance)
    {
        object parser = CreateParser();
        object original = Pattern(Root, Alt(Token(A)));
        Invoke(parser, "AddPattern", original);
        object duplicate = sameInstance ? original : Create("ProductionPattern", Root, "Other");
        if (!sameInstance)
        {
            Invoke(duplicate, "AddAlternative", Alt(Token(B)));
        }

        AssertInvalidProduction(parser, duplicate);
    }

    [Test]
    public void DistinctProductionsMayHaveIdenticalAlternatives()
    {
        object parser = CreateParser("aa");
        Add(parser, Root, Alt(Production(Left), Production(Right)));
        Add(parser, Left, Alt(Token(A)));
        Add(parser, Right, Alt(Token(A)));
        AssertParse(parser, "Root(Left(a),Right(a))");
    }

    [Test]
    public void RightRecursionConsumesATokenBeforeEachNestedProduction()
    {
        object parser = CreateParser("aaa");
        Add(parser, Root, Alt(Token(A), Production(Root, 0)));
        AssertParse(parser, "Root(a,Root(a,Root(a)))");
    }

    [Test]
    public void IndirectRecursionWithoutConsumingATokenIsALoop()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left)));
        Add(parser, Left, Alt(Production(Root)));
        AssertRejected(parser, "INFINITE_LOOP");
    }

    [Test]
    public void OptionalReferencesCanFormALoopEvenWithATerminatingAlternative()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left)));
        Add(parser, Left, Alt(Production(Right, 0), Token(A)));
        Add(parser, Right, Alt(Token(C)), Alt(Production(Root, 0), Token(B)));
        AssertRejected(parser, "INFINITE_LOOP");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void UnboundedCommonPrefixPreventsChoosingAnAlternative(bool separateProductions)
    {
        object parser = CreateParser();
        AddChoice(parser, Alt(Token(A, 0, -1), Token(B)), Alt(Token(A, 1, -1), Token(C)), separateProductions);
        AssertRejected(parser, "INHERENT_AMBIGUITY");
    }

    [TestCase("ab", "Root(a,b)", false)]
    [TestCase("aac", "Root(a,a,c)", false)]
    [TestCase("ab", "Root(Left(a,b))", true)]
    [TestCase("aab", "Root(Left(a,a,b))", true)]
    [TestCase("aac", "Root(Right(a,a,c))", true)]
    [TestCase("aaac", "Root(Right(a,a,a,c))", true)]
    public void BoundedPrefixAllowsLookAheadToSelectTheBranch(string input, string expected, bool separateProductions)
    {
        object parser = CreateParser(input);
        AddChoice(parser, Alt(Token(A), Token(A, 0), Token(B)), Alt(Token(A, 1, -1), Token(C)), separateProductions);
        AssertParse(parser, expected);
    }

    [Test]
    public void OptionalTokenCannotBeDistinguishedFromAnUnboundedRun()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Token(A, 0), Token(A, 1, -1)));
        AssertRejected(parser, "INHERENT_AMBIGUITY");
    }

    [TestCase("ab", "Root(a,b)")]
    [TestCase("aab", "Root(a,a,b)")]
    public void OptionalTokenLeavesTheRequiredSuffixIntact(string input, string expected)
    {
        object parser = CreateParser(input);
        Add(parser, Root, Alt(Token(A, 0), Token(A), Token(B)));
        AssertParse(parser, expected);
    }

    [Test]
    public void OptionalRecursiveProductionConflictsWithFollowingRepetition()
    {
        object parser = CreateParser();
        Add(parser, Root, Alt(Production(Left, 0), Production(Right), Token(B)));
        Add(parser, Left, Alt(Token(A), Production(Left, 0)));
        Add(parser, Right, Alt(Token(A, 1, -1)));
        AssertRejected(parser, "INHERENT_AMBIGUITY");
    }

    [TestCase("aa", "Root(a,a)")]
    [TestCase("abaa", "Root(Left(a,b),a,a)")]
    public void SecondTokenDeterminesWhetherToEnterOptionalProduction(string input, string expected)
    {
        object parser = CreateParser(input);
        Add(parser, Root, Alt(Production(Left, 0), Token(A, 1, -1)));
        Add(parser, Left, Alt(Token(A), Token(B)));
        AssertParse(parser, expected);
    }

    private static void AddChoice(object parser, object left, object right, bool separateProductions)
    {
        if (separateProductions)
        {
            Add(parser, Root, Alt(Production(Left)), Alt(Production(Right)));
            Add(parser, Left, left);
            Add(parser, Right, right);
        }
        else
        {
            Add(parser, Root, left, right);
        }
    }

    private static Action<object> Token(int id, int min = 1, int max = 1) =>
        alt => Invoke(alt, "AddToken", id, min, max);

    private static Action<object> Production(int id, int min = 1, int max = 1) =>
        alt => Invoke(alt, "AddProduction", id, min, max);

    private static object Alt(params Action<object>[] elements)
    {
        object alternative = Create("ProductionPatternAlternative");
        foreach (Action<object> add in elements)
        {
            add(alternative);
        }

        return alternative;
    }

    private static object Pattern(int id, params object[] alternatives)
    {
        string name = id switch
        {
            Root => nameof(Root),
            Left => nameof(Left),
            Right => nameof(Right),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        object pattern = Create("ProductionPattern", id, name);
        foreach (object alternative in alternatives)
        {
            Invoke(pattern, "AddAlternative", alternative);
        }

        return pattern;
    }

    private static void Add(object parser, int id, params object[] alternatives) =>
        Invoke(parser, "AddPattern", Pattern(id, alternatives));

    private static void AssertInvalidProduction(object parser, object pattern) =>
        AssertParsingError(() => Invoke(parser, "AddPattern", pattern), "ParserCreationException", "INVALID_PRODUCTION");

    private static void AssertRejected(object parser, string category) =>
        AssertParsingError(() => Invoke(parser, "Prepare"), "ParserCreationException", category);

    private static void AssertParse(object parser, string expected)
    {
        Invoke(parser, "Prepare");
        Assert.That(Tree(Invoke(parser, "Parse")!), Is.EqualTo(expected));
    }

    private static string Tree(object node)
    {
        string name = (string)Property(node, "Name")!;
        int count = (int)Property(node, "Count")!;
        if (count == 0)
        {
            return name;
        }

        string[] children = new string[count];
        for (int i = 0; i < count; i++)
        {
            children[i] = Tree(Invoke(node, "get_Item", i)!);
        }

        return name + "(" + string.Join(",", children) + ")";
    }
}
