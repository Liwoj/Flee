using System;
using System.IO;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture("StackParser")]
[TestFixture("RecursiveDescentParser")]
public class ParserFormattingTests
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Unresolved = "Root (100) = <undefined production 200>\n\n";
    private const string Grammar = "Root (100) = \"a\" \"b\"\n           | \"a\" \"c\"\n";
    private readonly string _parserName;

    public ParserFormattingTests(string parserName)
    {
        _parserName = parserName;
    }

    [Test]
    public void RegisteredProductionUsesItsNameBeforeAndAfterPreparation()
    {
        object parser = CreateParser();
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddProduction", 200, 1, 1);
        AddRoot(parser, alternative);
        object item = Create("ProductionPattern", 200, "Item");
        Invoke(item, "AddAlternative", CreateAlternative(2));
        Invoke(parser, "AddPattern", item);

        const string expected = "Root (100) = Item\n\nItem (200) = \"a\" \"b\"\n\n";
        Assert.That(parser.ToString(), Is.EqualTo(expected));
        Invoke(parser, "Prepare");
        Assert.That(parser.ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void MissingProductionIsVisibleBeforeAndAfterFailedValidation()
    {
        object parser = CreateParser();
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddProduction", 200, 1, 1);
        AddRoot(parser, alternative);

        Assert.That(parser.ToString(), Is.EqualTo(Unresolved));
        TargetInvocationException? error = Assert.Throws<TargetInvocationException>(() => Invoke(parser, "Prepare"));
        Assert.That(error.InnerException!.GetType().Name, Is.EqualTo("ParserCreationException"));
        Assert.That(error.InnerException.Message, Is.EqualTo(
            "production 'Root' is invalid, as an undefined production pattern id (200) is referenced"));
        Assert.That(parser.ToString(), Is.EqualTo(Unresolved));
    }

    [Test]
    public void FormattingDoesNotPrepareAlternatives()
    {
        object parser = CreateParser();
        object first = CreateAlternative(2);
        object second = CreateAlternative(3);
        AddRoot(parser, first, second);

        Assert.That(parser.ToString(), Is.EqualTo(Grammar + "\n"));
        foreach (object alternative in new[] { first, second })
        {
            PropertyInfo lookAhead = alternative.GetType().GetProperty("LookAhead", Internal)!;
            Assert.That(lookAhead.GetValue(alternative), Is.Null);
        }
    }

    [Test]
    public void PreparedGrammarIncludesTwoTokenLookAhead()
    {
        object parser = CreateParser();
        AddRoot(parser, CreateAlternative(2), CreateAlternative(3));
        Invoke(parser, "Prepare");

        Assert.That(parser.ToString(), Is.EqualTo(Grammar +
            "Using 2 token look-ahead for alternative 1: {\n  [\"a\" \"b\"]\n}\n" +
            "Using 2 token look-ahead for alternative 2: {\n  [\"a\" \"c\"]\n}\n\n"));
    }

    private object CreateParser()
    {
        object parser = Create(_parserName, new StringReader(""));
        object tokenizer = parser.GetType().GetProperty("Tokenizer")!.GetValue(parser)!;
        Type patternType = ParsingType("TokenPattern+PatternType");
        object literal = Enum.Parse(patternType, "STRING");
        int id = 1;
        foreach (string token in new[] { "a", "b", "c" })
        {
            Invoke(tokenizer, "AddPattern", Create("TokenPattern", id++, token, literal, token), true);
        }

        return parser;
    }

    private static void AddRoot(object parser, params object[] alternatives)
    {
        object root = Create("ProductionPattern", 100, "Root");
        foreach (object alternative in alternatives)
        {
            Invoke(root, "AddAlternative", alternative);
        }

        Invoke(parser, "AddPattern", root);
    }

    private static object CreateAlternative(int secondToken)
    {
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddToken", 1, 1, 1);
        Invoke(alternative, "AddToken", secondToken, 1, 1);
        return alternative;
    }

    private static Type ParsingType(string name) =>
        typeof(ExpressionContext).Assembly.GetType("Flee.Parsing." + name, true)!;

    private static object Create(string name, params object[] args) =>
        Activator.CreateInstance(ParsingType(name), args)!;

    private static void Invoke(object target, string method, params object[] args)
    {
        target.GetType().GetMethod(method)!.Invoke(target, args);
    }
}
