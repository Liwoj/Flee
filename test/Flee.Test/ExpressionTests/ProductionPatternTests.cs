using System;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ProductionPatternTests
{
    private static readonly Type PatternType = typeof(ExpressionContext).Assembly.GetType("Flee.Parsing.ProductionPattern", true)!;
    private static readonly PropertyInfo DefaultAlternative = PatternType.GetProperty(
        "DefaultAlternative", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [Test]
    public void EmptyPatternHasNoDefaultAfterClearingOrRejectingAnAlternative()
    {
        object pattern = CreatePattern();
        DefaultAlternative.SetValue(pattern, null);
        Assert.That(DefaultAlternative.GetValue(pattern), Is.Null);

        AssertRejected(pattern, CreateAlternative(1));
        Assert.That(DefaultAlternative.GetValue(pattern), Is.Null);
    }

    [Test]
    public void DefaultCanSelectEitherRegisteredAlternativeAndBeCleared()
    {
        object first = CreateAlternative(1);
        object second = CreateAlternative(2);
        object pattern = CreatePattern(first, second);

        DefaultAlternative.SetValue(pattern, first);
        Assert.That(DefaultAlternative.GetValue(pattern), Is.SameAs(first));
        DefaultAlternative.SetValue(pattern, second);
        Assert.That(DefaultAlternative.GetValue(pattern), Is.SameAs(second));
        DefaultAlternative.SetValue(pattern, null);
        Assert.That(DefaultAlternative.GetValue(pattern), Is.Null);
    }

    [TestCase(3)]
    [TestCase(2)]
    public void UnregisteredInstanceCannotReplaceDefaultEvenWhenStructurallyEqual(int token)
    {
        object second = CreateAlternative(2);
        object pattern = CreatePattern(CreateAlternative(1), second);
        DefaultAlternative.SetValue(pattern, second);

        AssertRejected(pattern, CreateAlternative(token));
        Assert.That(DefaultAlternative.GetValue(pattern), Is.SameAs(second));
    }

    private static void AssertRejected(object pattern, object alternative)
    {
        Assert.That(() => DefaultAlternative.SetValue(pattern, alternative),
            Throws.TypeOf<TargetInvocationException>().With.InnerException.TypeOf<ArgumentException>());
    }

    private static object CreatePattern(params object[] alternatives)
    {
        object pattern = Activator.CreateInstance(PatternType, 1, "Test")!;
        foreach (object alternative in alternatives)
        {
            PatternType.GetMethod("AddAlternative")!.Invoke(pattern, new[] { alternative });
        }

        return pattern;
    }

    private static object CreateAlternative(int token)
    {
        Type type = DefaultAlternative.PropertyType;
        object alternative = Activator.CreateInstance(type)!;
        type.GetMethod("AddToken")!.Invoke(alternative, new object[] { token, 1, 1 });
        return alternative;
    }
}
