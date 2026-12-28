// Scenarios adapted from Grammatica TestProductionPattern.cs (2d1bbe9).
// Copyright (c) 2003-2015 Per Cederberg. All rights reserved. See LICENSES/Grammatica.txt.

using System;
using System.Reflection;
using static Flee.Test.ExpressionTests.ParsingRuntime;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class ProductionPatternTests
{
    private const int Root = 100;
    private static readonly PropertyInfo DefaultAlternative = ParsingType("ProductionPattern").GetProperty(
        "DefaultAlternative", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void LeftRecursionDependsOnWhetherThePrefixCanBeSkipped(int minimum, bool expected)
    {
        object pattern = CreatePattern();
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddProduction", 200, 0, -1);
        Invoke(alternative, "AddToken", 1, minimum, 1);
        Invoke(alternative, "AddProduction", Root, 0, 1);
        Invoke(alternative, "AddToken", 2, 1, 1);
        Invoke(pattern, "AddAlternative", alternative);

        Assert.That(Invoke(pattern, "IsLeftRecursive"), Is.EqualTo(expected));
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void AnyFullyOptionalAlternativeAllowsEmptyInput(int minimum, bool expected)
    {
        object pattern = CreatePattern();
        Invoke(pattern, "AddAlternative", CreateAlternative(1));
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddProduction", 200, 0, -1);
        Invoke(alternative, "AddToken", 1, minimum, 1);
        Invoke(pattern, "AddAlternative", alternative);

        Assert.That(Invoke(pattern, "IsMatchingEmpty"), Is.EqualTo(expected));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void DuplicateAlternativeIsRejectedWithoutChangingThePattern(bool sameInstance)
    {
        object pattern = CreatePattern();
        object original = CreateAlternative(1);
        Invoke(pattern, "AddAlternative", original);
        object duplicate = sameInstance ? original : CreateAlternative(1);

        Exception error = AssertParsingError(() => Invoke(pattern, "AddAlternative", duplicate),
            "ParserCreationException", "INVALID_PRODUCTION");
        Assert.That(Property(error, "Name"), Is.EqualTo("Root"));
        Assert.That(Property(pattern, "Count"), Is.EqualTo(1));
    }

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
        object pattern = Create("ProductionPattern", Root, "Root");
        foreach (object alternative in alternatives)
        {
            Invoke(pattern, "AddAlternative", alternative);
        }

        return pattern;
    }

    private static object CreateAlternative(int token)
    {
        object alternative = Create("ProductionPatternAlternative");
        Invoke(alternative, "AddToken", token, 1, 1);
        return alternative;
    }
}
