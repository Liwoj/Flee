using System;
using System.Collections.Generic;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

[TestFixture]
public class InternalComparisonTests
{
    private static IEnumerable<TestCaseData> Instances()
    {
        yield return new TestCaseData(CreateLocation(0)).SetArgDisplayNames("ILLocation");
        yield return new TestCaseData(CreateMethod(nameof(Math.Abs), typeof(int))).SetArgDisplayNames("CustomMethodInfo");
    }

    [TestCaseSource(nameof(Instances))]
    public void Equals_Null_ReturnsFalse(object instance)
    {
        Assert.That(AreEqual(instance, null), Is.False);
    }

    [TestCaseSource(nameof(Instances))]
    public void Equals1_Null_ReturnsFalse(object instance)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo equals = instance.GetType().GetMethod("Equals1", flags)!;

        Assert.That(equals.Invoke(instance, [null]), Is.False);
    }

    [TestCaseSource(nameof(Instances))]
    public void CompareTo_Null_ReturnsPositive(object instance)
    {
        Assert.That(Compare(instance, null), Is.Positive);
    }

    [Test]
    public void ILLocation_DifferentInstances_CompareByPosition()
    {
        object first = CreateLocation(10);
        object same = CreateLocation(10);
        object later = CreateLocation(20);

        AssertOrdering(first, same, later);
    }

    [Test]
    public void CustomMethodInfo_DifferentMethods_CompareByScore()
    {
        object exact = CreateMethod(nameof(Math.Abs), typeof(int));
        object tied = CreateMethod(nameof(Math.Sign), typeof(int));
        object widened = CreateMethod(nameof(Math.Abs), typeof(long));

        AssertOrdering(exact, tied, widened);
    }

    private static void AssertOrdering(object first, object tied, object later)
    {
        Assert.That(AreEqual(first, tied), Is.True);
        Assert.That(Compare(first, tied), Is.Zero);
        Assert.That(AreEqual(first, later), Is.False);
        Assert.That(Compare(first, later), Is.Negative);
        Assert.That(Compare(later, first), Is.Positive);
    }

    private static bool AreEqual(object instance, object? other)
    {
        Type contract = typeof(IEquatable<>).MakeGenericType(instance.GetType());
        return (bool)contract.GetMethod("Equals")!.Invoke(instance, [other])!;
    }

    private static int Compare(object instance, object? other)
    {
        Type contract = typeof(IComparable<>).MakeGenericType(instance.GetType());
        return (int)contract.GetMethod("CompareTo")!.Invoke(instance, [other])!;
    }

    private static object CreateLocation(int position)
    {
        Type type = typeof(ExpressionContext).Assembly.GetType("Flee.InternalTypes.ILLocation", throwOnError: true)!;
        return Activator.CreateInstance(type, position)!;
    }

    private static object CreateMethod(string name, Type parameterType)
    {
        Type type = typeof(ExpressionContext).Assembly.GetType("Flee.InternalTypes.CustomMethodInfo", throwOnError: true)!;
        MethodInfo target = typeof(Math).GetMethod(name, [parameterType])!;
        object method = Activator.CreateInstance(type, target)!;
        type.GetMethod("ComputeScore")!.Invoke(method, [new[] { typeof(int) }]);
        return method;
    }
}
