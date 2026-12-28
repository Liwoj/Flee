using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using static Flee.Test.ExpressionTests.ParsingRuntime;

namespace Flee.Test.ExpressionTests;

// StackParser computes look-ahead within a single alternative. A variable-length tail
// must not compete with the continuation of an enclosing production (issue #213).
internal static class GrammarTailConflicts
{
    private readonly struct Element
    {
        public Element(object element)
        {
            Id = (int)Property(element, "Id")!;
            IsToken = (bool)Invoke(element, "IsToken")!;
            Min = (int)Property(element, "MinCount")!;
            Max = (int)Property(element, "MaxCount")!;
        }

        public int Id { get; }
        public bool IsToken { get; }
        public int Min { get; }
        public int Max { get; }
    }

    private static IEnumerable<object> Items(object parent)
    {
        int count = (int)Property(parent, "Count")!;
        for (int i = 0; i < count; i++)
        {
            yield return Invoke(parent, "get_Item", i)!;
        }
    }

    private sealed class Rule
    {
        public Rule(object pattern)
        {
            Name = (string)Property(pattern, "Name")!;
            Alternatives = Items(pattern)
                .Select(alt => Items(alt).Select(item => new Element(item)).ToArray())
                .ToArray();
        }

        public string Name { get; }
        public Element[][] Alternatives { get; }
        public HashSet<int> First { get; } = new();
        public HashSet<int> Follow { get; } = new();
    }

    internal static IEnumerable<string> Find(object parser)
    {
        Invoke(parser, "Prepare");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo getPatterns = parser.GetType().GetMethod("GetPatterns", flags)!;
        var patterns = (ICollection)getPatterns.Invoke(parser, null)!;
        var rules = patterns.Cast<object>().ToDictionary(
            pattern => (int)Property(pattern, "Id")!, pattern => new Rule(pattern));

        // FIRST and FOLLOW only grow. Iterate until indirect and recursive calls add no more tokens.
        int Size() => rules.Values.Sum(rule => rule.First.Count + rule.Follow.Count);
        int previous;
        do
        {
            previous = Size();
            foreach (Rule rule in rules.Values)
            {
                foreach (Element[] alt in rule.Alternatives)
                {
                    Propagate(rules, rule, alt);
                }
            }
        } while (Size() != previous);

        object tokenizer = Property(parser, "Tokenizer")!;
        foreach (Rule rule in rules.Values)
        {
            for (int branch = 0; branch < rule.Alternatives.Length; branch++)
            {
                Element[] alt = rule.Alternatives[branch];
                // An optional suffix can expose earlier elements to the caller too.
                for (int i = alt.Length - 1; i >= 0; i--)
                {
                    Element element = alt[i];
                    if (element.Min != element.Max)
                    {
                        foreach (int token in Starts(rules, element).Intersect(rule.Follow))
                        {
                            object? description = Invoke(tokenizer, "GetPatternDescription", token);
                            yield return $"{rule.Name} alternative {branch + 1}, element {i + 1}: {description} ({token})";
                        }
                    }

                    if (element.Min > 0)
                    {
                        break;
                    }
                }
            }
        }
    }

    private static IEnumerable<int> Starts(Dictionary<int, Rule> rules, Element element) =>
        element.IsToken ? new[] { element.Id } : rules[element.Id].First;

    private static void Propagate(Dictionary<int, Rule> rules, Rule rule, Element[] alt)
    {
        // Walk backwards so next contains the possible tokens after this element.
        // EOF cannot start an element, so it needs no token ID.
        var next = new HashSet<int>(rule.Follow);
        for (int i = alt.Length - 1; i >= 0; i--)
        {
            Element element = alt[i];
            if (!element.IsToken)
            {
                Rule child = rules[element.Id];
                child.Follow.UnionWith(next);
                if (element.Max > 1)
                {
                    child.Follow.UnionWith(child.First);
                }
            }

            // StackParser rejects nullable productions, so only a zero minimum permits skipping.
            if (element.Min > 0)
            {
                next.Clear();
            }

            next.UnionWith(Starts(rules, element));
        }

        rule.First.UnionWith(next);
    }
}
