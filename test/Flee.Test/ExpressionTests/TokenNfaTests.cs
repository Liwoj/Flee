using System;
using System.IO;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class TokenNfaTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Type s_state = ParsingType("NFAState");
    private static readonly Type s_transition = ParsingType("NFATransition");
    private static readonly Type s_pattern = ParsingType("TokenPattern");

    [Test]
    public void MergeInto_PreservesEdgeOrderIdentityLoopsAndTargetAcceptance()
    {
        object source = NewState();
        object target = NewState();
        object other = NewState();
        object pattern = Pattern(1, "a");
        Property(target, "Value").SetValue(target, pattern);
        Connect(target, target);
        Connect(other, source);
        Connect(source, source);
        Connect(source, target);
        Connect(target, source);
        object epsilon = Create(ParsingType("NFAEpsilonTransition"), other);
        AddTransition(source, epsilon);
        object original = Edges(target, "Outgoing")[0];
        object incoming = Edges(other, "Outgoing")[0];
        object loop = Edges(source, "Outgoing")[0];
        object forward = Edges(source, "Outgoing")[1];
        object reverse = Edges(target, "Outgoing")[1];

        Merge(source, target);

        Assert.That(Edges(target, "Incoming"), Is.EqualTo(new[] { original, forward, incoming, loop, reverse }));
        Assert.That(Edges(target, "Outgoing"), Is.EqualTo(new[] { original, reverse, loop, forward, epsilon }));
        Assert.That(Get(forward, "State"), Is.SameAs(target));
        Assert.That(Get(reverse, "State"), Is.SameAs(target));
        Assert.That(Edges(other, "Incoming"), Is.EqualTo(new[] { epsilon }));
        Assert.That(Get(incoming, "State"), Is.SameAs(target));
        Assert.That(Get(loop, "State"), Is.SameAs(target));
        Assert.That(Get(epsilon, "State"), Is.SameAs(other));
        Assert.That(Get(target, "Value"), Is.SameAs(pattern));
        Assert.That(Get(target, "EpsilonOut"), Is.True);
    }

    [Test]
    public void MergeInto_InvalidArgumentsOrAcceptingSource_LeaveBothStatesIntact()
    {
        object source = NewState();
        object target = NewState();
        Connect(source, source);
        object loop = Edges(source, "Outgoing")[0];

        Reject<ArgumentNullException>(() => Merge(source, null));
        Reject<ArgumentException>(() => Merge(target, target));
        Reject<ArgumentException>(() => Merge(source, source));
        object pattern = Pattern(1, "a");
        Property(source, "Value").SetValue(source, pattern);
        Reject<InvalidOperationException>(() => Merge(source, target));

        Assert.That(Get(source, "Value"), Is.SameAs(pattern));
        Assert.That(Edges(source, "Incoming"), Is.EqualTo(new[] { loop }));
        Assert.That(Edges(source, "Outgoing"), Is.EqualTo(new[] { loop }));
        Assert.That(Get(loop, "State"), Is.SameAs(source));
        Assert.That(Call(target, "HasTransitions"), Is.False);
    }

    [Test]
    public void MergeInto_ConsumedStateRejectsTraversalAndMutationEvenWhenEmpty()
    {
        object source = NewState();
        object target = NewState();
        object queue = Create(ParsingType("NFAStateQueue"));
        object detached = Create(ParsingType("NFAEpsilonTransition"), source);
        Merge(source, target);

        Reject<InvalidOperationException>(() => Merge(source, target));
        Reject<InvalidOperationException>(() => Merge(target, source));
        Reject<InvalidOperationException>(() => Merge(source, source));
        Reject<InvalidOperationException>(() => Get(source, "Incoming"));
        Reject<InvalidOperationException>(() => Get(source, "Outgoing"));
        Reject<InvalidOperationException>(() => Get(source, "Value"));
        Reject<InvalidOperationException>(() => Property(source, "Value").SetValue(source, Pattern(1, "a")));
        Reject<InvalidOperationException>(() => Call(source, "HasTransitions"));
        Reject<InvalidOperationException>(() => Call(source, "IsAsciiOutgoing"));
        Reject<InvalidOperationException>(() => Call(source, "MatchEmpty", queue));
        Reject<InvalidOperationException>(() => Call(source, "MatchTransitions", 'a', queue, true));
        Reject<InvalidOperationException>(() => Connect(source, target));
        Reject<InvalidOperationException>(() => Connect(target, source));
        Reject<InvalidOperationException>(() => AddTransition(target, detached));
        Reject<InvalidOperationException>(() => AddTransition(source, Create(ParsingType("NFAEpsilonTransition"), target)));
        Reject<ArgumentNullException>(() => AddTransition(target, null));
        Reject<ArgumentNullException>(() => Property(detached, "State").SetValue(detached, null));
        Reject<InvalidOperationException>(() => Property(detached, "State").SetValue(detached, source));

        Assert.That(Call(target, "HasTransitions"), Is.False);
        Assert.That(Get(target, "EpsilonOut"), Is.False);
        Assert.That(Get(queue, "Empty"), Is.True);
    }

    [TestCase("NFADigitTransition", "059", "/:A_\u0665")]
    [TestCase("NFANonDigitTransition", "/:A_\u0665", "059")]
    [TestCase("NFAWordTransition", "AZaz09_", "/:@[`{é\u0665")]
    [TestCase("NFANonWordTransition", "/:@[`{é\u0665", "AZaz09_")]
    [TestCase("NFAWhitespaceTransition", " \t\v\f\r\n", "a\u00A0\u0085\u2028\u2029")]
    [TestCase("NFANonWhitespaceTransition", "a\u00A0\u0085\u2028\u2029", " \t\v\f\r\n")]
    [TestCase("NFADotTransition", "aé \t\v\f", "\r\n\u0085\u2028\u2029")]
    public void Match_CharacterClassTransition_AcceptsOnlyClassMembers(string type, string members, string others)
    {
        object transition = Create(ParsingType(type), NewState());

        foreach (char ch in members)
        {
            Assert.That(Call(transition, "Match", ch), Is.True, $"U+{(int)ch:X4}");
        }

        foreach (char ch in others)
        {
            Assert.That(Call(transition, "Match", ch), Is.False, $"U+{(int)ch:X4}");
        }
    }

    [TestCase("(ab|cd)+x", "abcdabx")]
    [TestCase("a*b", "aaab")]
    [TestCase("a*", "aaa")]
    [TestCase("(ab|c)*de", "de")]
    [TestCase("a?b+", "abbb")]
    [TestCase("a*b*", "aaabb")]
    [TestCase("(a+)+", "aaa")]
    [TestCase("a*|b*", "bbb")]
    public void Tokenizer_AlternationAndRepetition_SelectLongestThenFirstMatch(string regex, string input)
    {
        object tokenizer = Create(ParsingType("Tokenizer"), new StringReader(input));
        object first = Pattern(3, regex);
        object second = Pattern(2, regex);
        object shorter = Pattern(1, ".");
        foreach (object pattern in new[] { shorter, first, second })
        {
            Call(tokenizer, "AddPattern", pattern, true);
            Assert.That(Get(pattern, "DebugInfo"), Does.StartWith("DFA regexp; "));
        }

        object token = Call(tokenizer, "Next") ?? throw new AssertionException("Expected a token.");
        Assert.That(Get(token, "Id"), Is.EqualTo(3));
        Assert.That(Get(token, "Image"), Is.EqualTo(input));
        Assert.That(Call(tokenizer, "Next"), Is.Null);
    }

    private static Type ParsingType(string name) =>
        typeof(ExpressionContext).Assembly.GetType("Flee.Parsing." + name) ?? throw new TypeLoadException(name);

    private static object Create(Type type, params object[] args) =>
        Activator.CreateInstance(type, args) ?? throw new MissingMethodException(type.FullName, ".ctor");

    private static object NewState() => Create(s_state);

    private static object Pattern(int id, string regex)
    {
        Type kind = s_pattern.GetNestedType("PatternType") ?? throw new TypeLoadException("PatternType");

        return Create(s_pattern, id, "Test" + id, Enum.Parse(kind, "REGEXP"), regex);
    }

    private static PropertyInfo Property(object instance, string name) =>
        instance.GetType().GetProperty(name, Instance) ?? throw new MissingMemberException(instance.GetType().FullName, name);

    private static object? Get(object instance, string name) => Property(instance, name).GetValue(instance);

    private static object[] Edges(object state, string name) =>
        Get(state, name) as object[] ?? throw new AssertionException(name);

    private static object? Call(object instance, string name, params object?[] args)
    {
        MethodInfo method = instance.GetType().GetMethod(name) ?? throw new MissingMethodException(name);

        return method.Invoke(instance, args);
    }

    private static void Merge(object source, object? target) => Call(source, "MergeInto", target);

    private static void Connect(object source, object target)
    {
        MethodInfo method = s_state.GetMethod("AddOut", [typeof(char), typeof(bool), s_state])
            ?? throw new MissingMethodException("AddOut");

        method.Invoke(source, ['0', true, target]);
    }

    private static void AddTransition(object source, object? transition)
    {
        MethodInfo method = s_state.GetMethod("AddOut", [s_transition]) ?? throw new MissingMethodException("AddOut");
        method.Invoke(source, [transition]);
    }

    private static void Reject<T>(Action action) where T : Exception =>
        Assert.That(action, Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf<T>());
}
